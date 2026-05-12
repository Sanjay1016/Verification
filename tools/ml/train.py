"""
Train a classifier on artifacts/ml/dataset.csv, compare several models via CV,
pick the best by a configurable metric, export ONNX, metrics, plots.

Understanding metrics (nothing is "forced" — all values come from model predictions vs labels):

  ROC-AUC (area under the ROC curve) is between 0 and 1. It measures how well predicted
  probabilities *rank* positives above negatives. A value like 0.75 means the curve's
  area is 0.75 (often described as 75% of the "perfect" ranking scale) — it is NOT the
  same thing as "75% accuracy." AUC = 1.0 means on that dataset split, ranking is
  perfect (all positives get higher P than negatives); it is computed from the model,
  not set by hand.

Model selection (env TRAIN_MODEL_SCORING, default: roc_auc):
  - roc_auc — recommended: pure ranking quality from cross-validated scores.
  - f1 — F1 using sklearn's default 0.5 decision rule on predicted labels.
  - accuracy_at_075 — optional: CV accuracy if you classify positive only when P>=EVAL_PROB_THRESHOLD
    (ties to production threshold; use only if you explicitly want that).

Data leakage (summary):
  - Labels are NOT in the feature columns; train.py only learns from FEATURE_COLS + label.
  - Perfect ROC-AUC often comes from easy separation + correlated heuristic features in
    DatasetBuilder (positives are gold matches; negatives are other keys). That inflates
    scores vs truly unseen channels — not the same as pasting the label into X.
  - train/test is a random row split; rows for the same target can appear in both sets
    (group leakage if you need generalization to new targets only).

Run from repo root: python tools/ml/train.py
"""
from __future__ import annotations

import json
import os
import sys
from datetime import datetime, timezone
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd
from sklearn.base import clone
from sklearn.ensemble import GradientBoostingClassifier, RandomForestClassifier
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import (
    accuracy_score,
    average_precision_score,
    classification_report,
    confusion_matrix,
    f1_score,
    make_scorer,
    precision_recall_curve,
    precision_score,
    recall_score,
    roc_auc_score,
    roc_curve,
)
from sklearn.model_selection import (
    StratifiedKFold,
    cross_val_score,
    learning_curve,
    train_test_split,
)
from sklearn.pipeline import Pipeline
from sklearn.preprocessing import StandardScaler
from skl2onnx import convert_sklearn
from skl2onnx.common.data_types import FloatTensorType

FEATURE_COLS = [
    "feat_token_jaccard",
    "feat_levenshtein",
    "feat_synonym_hit",
    "feat_abbrev_hit",
    "feat_type_compatible",
    "feat_required_target",
    "feat_enum_overlap",
    "feat_key_prefix_match",
    "feat_displayname_overlap",
]

# After training: binarize predicted probabilities at this value for extra metrics/plots only.
# Matches API `config/ml.json` "threshold" — not used to build training labels (no label leakage).
EVAL_PROB_THRESHOLD = 0.75

# Optional TRAIN_MODEL_SCORING=accuracy_at_075 only; same numeric value as EVAL_PROB_THRESHOLD.
PROB_THRESHOLD_FOR_SELECTION = EVAL_PROB_THRESHOLD


def _accuracy_at_prob_threshold(y_true, y_pred_proba, threshold: float) -> float:
    """Accuracy when predicting positive iff P(pos) >= threshold."""
    y_hat = (y_pred_proba[:, 1] >= threshold).astype(int)
    return float(accuracy_score(y_true, y_hat))


def _scorer_accuracy_at_075(y_true, y_pred_proba, **kwargs) -> float:
    # sklearn >= 1.7 may pass extra routing kwargs to the score function
    del kwargs
    return _accuracy_at_prob_threshold(y_true, y_pred_proba, PROB_THRESHOLD_FOR_SELECTION)


SCORER_ACCURACY_AT_075 = make_scorer(_scorer_accuracy_at_075, needs_proba=True)


def resolve_model_selection_scoring(
    metric_id: str | None,
) -> tuple[str, str | object, str]:
    """
    Returns (id, sklearn scoring name or scorer, human label for logs).
    """
    mid = (metric_id or "roc_auc").strip().lower()
    if mid in ("roc_auc", "roc", "auc"):
        return ("roc_auc", "roc_auc", "ROC-AUC")
    if mid in ("f1",):
        return ("f1", "f1", "F1 (default 0.5 threshold)")
    if mid in (
        "accuracy_at_075",
        "accuracy_at_threshold_0.75",
        "acc075",
        "acc_at_075",
    ):
        return (
            "accuracy_at_075",
            SCORER_ACCURACY_AT_075,
            f"accuracy@P>= {PROB_THRESHOLD_FOR_SELECTION}",
        )
    raise ValueError(
        f"Unknown TRAIN_MODEL_SCORING={metric_id!r}. "
        "Use: accuracy_at_075 | roc_auc | f1"
    )


def build_candidate_pipelines(random_state: int = 42) -> list[tuple[str, Pipeline]]:
    """Pipelines sklearn + skl2onnx can usually export to ONNX."""
    return [
        (
            "logistic_regression",
            Pipeline(
                [
                    ("scaler", StandardScaler()),
                    (
                        "clf",
                        LogisticRegression(
                            max_iter=2000,
                            random_state=random_state,
                            class_weight="balanced",
                        ),
                    ),
                ]
            ),
        ),
        (
            "random_forest",
            Pipeline(
                [
                    ("scaler", StandardScaler()),
                    (
                        "clf",
                        RandomForestClassifier(
                            n_estimators=120,
                            max_depth=10,
                            min_samples_leaf=2,
                            class_weight="balanced",
                            random_state=random_state,
                            n_jobs=-1,
                        ),
                    ),
                ]
            ),
        ),
        (
            "gradient_boosting",
            Pipeline(
                [
                    ("scaler", StandardScaler()),
                    (
                        "clf",
                        GradientBoostingClassifier(
                            n_estimators=100,
                            max_depth=3,
                            learning_rate=0.1,
                            random_state=random_state,
                        ),
                    ),
                ]
            ),
        ),
    ]


def stratified_cv_folds(y_train: np.ndarray) -> int:
    counts = np.bincount(y_train.astype(int))
    min_class = int(counts.min())
    # StratifiedKFold needs enough samples per class per fold
    return max(2, min(5, min_class))


def select_best_model(
    X_train: np.ndarray,
    y_train: np.ndarray,
    random_state: int = 42,
    selection_metric: str | None = None,
) -> tuple[str, Pipeline, list[dict], str, str]:
    """
    Compare models with stratified CV; maximize the chosen metric.
    On ties, prefer simpler / cheaper inference: logistic_regression > random_forest > gradient_boosting.
    """
    metric_id, sklearn_scoring, metric_label = resolve_model_selection_scoring(
        selection_metric
    )
    candidates = build_candidate_pipelines(random_state)
    n_splits = stratified_cv_folds(y_train)
    cv = StratifiedKFold(n_splits=n_splits, shuffle=True, random_state=random_state)

    rows: list[dict] = []
    for name, est in candidates:
        scores = cross_val_score(
            est,
            X_train,
            y_train,
            cv=cv,
            scoring=sklearn_scoring,
            n_jobs=-1,
        )
        mean_s = float(np.mean(scores))
        std_s = float(np.std(scores))
        rows.append(
            {
                "name": name,
                "metric": metric_id,
                "mean_score": mean_s,
                "std_score": std_s,
                "folds": n_splits,
            }
        )

    best_score = max(r["mean_score"] for r in rows)
    tie_eps = 1e-9
    tie_break_order = [
        "logistic_regression",
        "random_forest",
        "gradient_boosting",
    ]
    best_name: str | None = None
    for preferred in tie_break_order:
        for r in rows:
            if r["name"] == preferred and abs(r["mean_score"] - best_score) <= tie_eps:
                best_name = preferred
                break
        if best_name is not None:
            break
    assert best_name is not None
    best_est = next(p for n, p in candidates if n == best_name)
    clf = clone(best_est)
    clf.fit(X_train, y_train)
    return best_name, clf, rows, metric_id, metric_label


def metrics_at(y_true, y_hat, proba):
    return {
        "accuracy": float(accuracy_score(y_true, y_hat)),
        "precision": float(precision_score(y_true, y_hat, zero_division=0)),
        "recall": float(recall_score(y_true, y_hat, zero_division=0)),
        "f1": float(f1_score(y_true, y_hat, zero_division=0)),
        "roc_auc": float(roc_auc_score(y_true, proba))
        if len(np.unique(y_true)) > 1
        else 0.0,
    }


def export_onnx(clf: Pipeline, n_features: int, out_path: Path) -> None:
    options = {id(clf): {"zipmap": False}}
    initial_type = [("float_input", FloatTensorType([None, n_features]))]
    onnx_model = convert_sklearn(
        clf,
        initial_types=initial_type,
        target_opset=12,
        options=options,
    )
    with open(out_path, "wb") as f:
        f.write(onnx_model.SerializeToString())


def main() -> int:
    root = Path(__file__).resolve().parents[2]
    csv_path = root / "artifacts" / "ml" / "dataset.csv"
    out_dir = root / "artifacts" / "ml"
    out_dir.mkdir(parents=True, exist_ok=True)

    if not csv_path.exists():
        print(f"Dataset not found: {csv_path}. Run: .\\run.ps1 dataset", file=sys.stderr)
        return 1

    df = pd.read_csv(csv_path)
    for c in FEATURE_COLS:
        if c not in df.columns:
            print(f"Missing column {c}", file=sys.stderr)
            return 1

    X = df[FEATURE_COLS].astype(np.float32).values
    y = df["label"].astype(int).values

    pos = int(y.sum())
    neg = int(len(y) - pos)
    if pos < 2 or neg < 2:
        print(
            "Need at least 2 positives and 2 negatives for stratified split.",
            file=sys.stderr,
        )
        return 1

    X_train, X_test, y_train, y_test = train_test_split(
        X, y, test_size=0.2, random_state=42, stratify=y
    )

    selection_env = (os.environ.get("TRAIN_MODEL_SCORING") or "roc_auc").strip()
    print(
        f"Model comparison (CV on training split; metric={selection_env!r})..."
    )
    selected_name, clf, comparison, metric_id, metric_label = select_best_model(
        X_train, y_train, selection_metric=selection_env
    )
    for row in comparison:
        print(
            f"  {row['name']}: mean {metric_label}={row['mean_score']:.4f} "
            f"(+/- {row['std_score']:.4f}), folds={row['folds']}"
        )
    print(f"Selected: {selected_name}")

    y_proba = clf.predict_proba(X_test)[:, 1]
    y_pred_05 = (y_proba >= 0.5).astype(int)
    y_pred_075 = (y_proba >= EVAL_PROB_THRESHOLD).astype(int)

    train_proba = clf.predict_proba(X_train)[:, 1]
    train_pred = (train_proba >= EVAL_PROB_THRESHOLD).astype(int)

    test_metrics_05 = metrics_at(y_test, y_pred_05, y_proba)
    test_metrics_075 = metrics_at(y_test, y_pred_075, y_proba)
    train_metrics = metrics_at(y_train, train_pred, train_proba)

    cm = confusion_matrix(y_test, y_pred_075)
    print(f"Confusion matrix (threshold={EVAL_PROB_THRESHOLD}, test set):")
    print(cm)
    print("TN FP")
    print("FN TP")

    fig, ax = plt.subplots(figsize=(5, 4))
    ax.imshow(cm, interpolation="nearest", cmap=plt.cm.Blues)
    ax.set_title(
        f"Confusion matrix (test, threshold={EVAL_PROB_THRESHOLD}) — {selected_name}"
    )
    tick_marks = np.arange(2)
    ax.set_xticks(tick_marks)
    ax.set_yticks(tick_marks)
    ax.set_xticklabels(["Pred 0", "Pred 1"])
    ax.set_yticklabels(["True 0", "True 1"])
    thresh = cm.max() / 2.0
    for i in range(cm.shape[0]):
        for j in range(cm.shape[1]):
            ax.text(
                j,
                i,
                format(cm[i, j], "d"),
                ha="center",
                va="center",
                color="white" if cm[i, j] > thresh else "black",
            )
    plt.tight_layout()
    plt.savefig(out_dir / "confusion_matrix.png", dpi=120)
    plt.close()

    n_splits_lc = stratified_cv_folds(y_train)
    train_sizes, train_scores, val_scores = learning_curve(
        clf,
        X_train,
        y_train,
        cv=StratifiedKFold(n_splits=n_splits_lc, shuffle=True, random_state=42),
        scoring="f1",
        train_sizes=np.linspace(0.2, 1.0, 5),
        n_jobs=-1,
    )
    train_mean = np.mean(train_scores, axis=1)
    val_mean = np.mean(val_scores, axis=1)
    fig, ax = plt.subplots(figsize=(6, 4))
    ax.plot(train_sizes, train_mean, "o-", label="Train F1")
    ax.plot(train_sizes, val_mean, "o-", label="Val F1")
    ax.set_xlabel("Training examples")
    ax.set_ylabel("F1 score")
    ax.legend()
    ax.set_title(f"Learning curve (F1) — {selected_name}")
    plt.tight_layout()
    plt.savefig(out_dir / "learning_curve.png", dpi=120)
    plt.close()

    if len(np.unique(y_test)) > 1:
        fpr, tpr, _ = roc_curve(y_test, y_proba)
        fig, ax = plt.subplots(figsize=(5, 4))
        ax.plot(fpr, tpr, label=f"AUC={roc_auc_score(y_test, y_proba):.3f}")
        ax.plot([0, 1], [0, 1], "k--")
        ax.set_xlabel("FPR")
        ax.set_ylabel("TPR")
        ax.legend()
        ax.set_title(f"ROC curve (test) — {selected_name}")
        plt.tight_layout()
        plt.savefig(out_dir / "roc_curve.png", dpi=120)
        plt.close()

        prec, rec, _ = precision_recall_curve(y_test, y_proba)
        ap = average_precision_score(y_test, y_proba)
        fig, ax = plt.subplots(figsize=(5, 4))
        ax.plot(rec, prec, label=f"AP={ap:.3f}")
        ax.set_xlabel("Recall")
        ax.set_ylabel("Precision")
        ax.legend()
        ax.set_title(f"Precision-Recall (test) — {selected_name}")
        plt.tight_layout()
        plt.savefig(out_dir / "pr_curve.png", dpi=120)
        plt.close()

    onnx_path = out_dir / "model.onnx"
    try:
        export_onnx(clf, X.shape[1], onnx_path)
    except Exception as ex:
        print(f"ONNX export failed for {selected_name}: {ex}", file=sys.stderr)
        print("Falling back to logistic_regression...", file=sys.stderr)
        fb_name, fb_pipe = build_candidate_pipelines()[0]
        clf = clone(fb_pipe)
        clf.fit(X_train, y_train)
        selected_name = f"{fb_name}_onnx_fallback"
        y_proba = clf.predict_proba(X_test)[:, 1]
        y_pred_05 = (y_proba >= 0.5).astype(int)
        y_pred_075 = (y_proba >= EVAL_PROB_THRESHOLD).astype(int)
        train_proba = clf.predict_proba(X_train)[:, 1]
        train_pred = (train_proba >= EVAL_PROB_THRESHOLD).astype(int)
        test_metrics_05 = metrics_at(y_test, y_pred_05, y_proba)
        test_metrics_075 = metrics_at(y_test, y_pred_075, y_proba)
        train_metrics = metrics_at(y_train, train_pred, train_proba)
        cm = confusion_matrix(y_test, y_pred_075)
        export_onnx(clf, X.shape[1], onnx_path)

    print(f"Wrote {onnx_path}")

    import onnx

    m = onnx.load(str(onnx_path))
    outs = [o.name for o in m.graph.output]
    print("ONNX outputs:", outs)

    report = {
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "n_rows": int(len(df)),
        "pos": pos,
        "neg": neg,
        "selected_model": selected_name,
        "model_selection": {
            "scoring": metric_id,
            "scoring_label": metric_label,
            "env_TRAIN_MODEL_SCORING": selection_env,
            "prob_threshold_for_accuracy_metric": PROB_THRESHOLD_FOR_SELECTION,
            "description": "Stratified CV on training split; highest mean score wins.",
            "tie_break": "If mean score ties within numerical tolerance, prefer logistic_regression, then random_forest, then gradient_boosting.",
            "candidates": comparison,
        },
        "onnx_output_names": outs,
        "train_metrics_threshold_075": train_metrics,
        "test_metrics_threshold_05": test_metrics_05,
        "test_metrics_threshold_075": test_metrics_075,
        "thresholds": {
            "evaluated": [0.5, EVAL_PROB_THRESHOLD],
            "confusion_matrix_threshold": EVAL_PROB_THRESHOLD,
        },
        "confusion_matrix_test": cm.tolist(),
        "classification_report_test_075": classification_report(
            y_test, y_pred_075, output_dict=True, zero_division=0
        ),
    }
    with open(out_dir / "metrics.json", "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    print(f"Wrote {out_dir / 'metrics.json'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
