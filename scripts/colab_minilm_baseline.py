from __future__ import annotations

import argparse
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np
import pandas as pd
from sentence_transformers import SentenceTransformer
from sklearn.metrics import (
    accuracy_score,
    average_precision_score,
    f1_score,
    precision_score,
    recall_score,
    roc_auc_score,
)


"""Quick check: embed attribute pairs with MiniLM and print simple accuracy-style metrics (baseline, no fine-tune)."""


DEFAULT_MODEL = "sentence-transformers/all-MiniLM-L6-v2"


@dataclass
class PairMetrics:
    roc_auc: float
    pr_auc: float
    threshold: float
    accuracy: float
    precision: float
    recall: float
    f1: float


@dataclass
class RetrievalMetrics:
    groups: int
    top1_accuracy: float
    top3_accuracy: float
    mrr: float


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Pretrained MiniLM baseline on mapping pairs")
    parser.add_argument("--csv", type=Path, default=Path("/content/minilm_training_ready.csv"))
    parser.add_argument("--model", type=str, default=DEFAULT_MODEL)
    parser.add_argument("--batch-size", type=int, default=64)
    parser.add_argument(
        "--threshold",
        type=float,
        default=None,
        help="Cosine threshold for binary metrics. If omitted, best F1 threshold is used.",
    )
    return parser.parse_args()


def load_data(path: Path) -> pd.DataFrame:
    if not path.exists():
        raise FileNotFoundError(f"CSV not found: {path}")
    df = pd.read_csv(path)
    required_cols = {"left_text", "right_text", "label"}
    missing = required_cols - set(df.columns)
    if missing:
        raise ValueError(f"Missing required columns: {sorted(missing)}")
    df = df.dropna(subset=["left_text", "right_text", "label"]).copy()
    df["left_text"] = df["left_text"].astype(str)
    df["right_text"] = df["right_text"].astype(str)
    df["label"] = df["label"].astype(int)
    return df


def cosine_sim(left_emb: np.ndarray, right_emb: np.ndarray) -> np.ndarray:
    # SentenceTransformer returns unit-normalized vectors when normalize_embeddings=True.
    return np.sum(left_emb * right_emb, axis=1)


def choose_threshold(y_true: np.ndarray, y_score: np.ndarray) -> float:
    thresholds = np.linspace(-1.0, 1.0, 1001)
    best_t = 0.0
    best_f1 = -1.0
    for t in thresholds:
        y_pred = (y_score >= t).astype(int)
        score = f1_score(y_true, y_pred, zero_division=0)
        if score > best_f1:
            best_f1 = score
            best_t = float(t)
    return best_t


def pair_metrics(y_true: np.ndarray, y_score: np.ndarray, threshold: float | None) -> PairMetrics:
    chosen_t = choose_threshold(y_true, y_score) if threshold is None else threshold
    y_pred = (y_score >= chosen_t).astype(int)
    return PairMetrics(
        roc_auc=roc_auc_score(y_true, y_score),
        pr_auc=average_precision_score(y_true, y_score),
        threshold=float(chosen_t),
        accuracy=accuracy_score(y_true, y_pred),
        precision=precision_score(y_true, y_pred, zero_division=0),
        recall=recall_score(y_true, y_pred, zero_division=0),
        f1=f1_score(y_true, y_pred, zero_division=0),
    )


def retrieval_metrics(df: pd.DataFrame, scores: np.ndarray) -> RetrievalMetrics:
    tmp = df.copy()
    tmp["score"] = scores
    grouped = tmp.groupby("left_text", sort=False)

    groups = 0
    top1_hits = 0
    top3_hits = 0
    reciprocal_ranks: list[float] = []

    for _, grp in grouped:
        positives = grp[grp["label"] == 1]
        if positives.empty:
            continue
        groups += 1
        ranked = grp.sort_values("score", ascending=False).reset_index(drop=True)
        pos_indices = ranked.index[ranked["label"] == 1].tolist()
        first_pos_rank = pos_indices[0] + 1
        reciprocal_ranks.append(1.0 / first_pos_rank)
        if first_pos_rank == 1:
            top1_hits += 1
        if first_pos_rank <= 3:
            top3_hits += 1

    if groups == 0:
        return RetrievalMetrics(groups=0, top1_accuracy=0.0, top3_accuracy=0.0, mrr=0.0)

    return RetrievalMetrics(
        groups=groups,
        top1_accuracy=top1_hits / groups,
        top3_accuracy=top3_hits / groups,
        mrr=float(np.mean(reciprocal_ranks)),
    )


def print_summary(pair: PairMetrics, retrieval: RetrievalMetrics) -> None:
    pair_table = pd.DataFrame(
        [
            ["ROC-AUC", pair.roc_auc],
            ["PR-AUC", pair.pr_auc],
            ["Threshold", pair.threshold],
            ["Accuracy", pair.accuracy],
            ["Precision", pair.precision],
            ["Recall", pair.recall],
            ["F1", pair.f1],
        ],
        columns=["Metric", "Value"],
    )
    retrieval_table = pd.DataFrame(
        [
            ["Query groups", retrieval.groups],
            ["Top-1 Accuracy", retrieval.top1_accuracy],
            ["Top-3 Accuracy", retrieval.top3_accuracy],
            ["MRR", retrieval.mrr],
        ],
        columns=["Metric", "Value"],
    )

    print("\n=== Pair-level Metrics ===")
    print(pair_table.to_string(index=False))
    print("\n=== Retrieval Metrics ===")
    print(retrieval_table.to_string(index=False))


def main() -> None:
    args = parse_args()
    df = load_data(args.csv)

    model = SentenceTransformer(args.model)
    left_emb = model.encode(
        df["left_text"].tolist(),
        batch_size=args.batch_size,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=True,
    )
    right_emb = model.encode(
        df["right_text"].tolist(),
        batch_size=args.batch_size,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=True,
    )

    y_true = df["label"].to_numpy(dtype=int)
    y_score = cosine_sim(left_emb, right_emb)

    pair = pair_metrics(y_true, y_score, threshold=args.threshold)
    retrieval = retrieval_metrics(df, y_score)
    print_summary(pair, retrieval)


if __name__ == "__main__":
    main()
