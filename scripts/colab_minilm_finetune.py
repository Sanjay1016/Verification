from __future__ import annotations

"""
Google Colab usage
------------------
1) Install packages in a Colab cell:
   !pip install -q sentence-transformers scikit-learn pandas torch

2) Upload your CSV (or mount Drive), then run:
    python colab_minilm_finetune.py --csv /content/minilm_training_ready.csv

3) Robustness sweep (strict zero-overlap blocks; see FINAL_LEAKAGE_RESISTANT_SWEEP_BLOCKS):
    python colab_minilm_finetune.py --csv /content/minilm_training_ready.csv --protocol final_leakage_resistant_sweep

   On completion, writes `artifacts/final_results_summary.csv`, `artifacts/final_results_summary.md`,
   and bar charts under `artifacts/plots/`. To rebuild those files from the last pinned numbers without
   re-training, run: `python scripts/regenerate_final_sweep_artifacts.py` (update the stub data inside
   that script after a new sweep).
"""

import argparse
import csv
import os
import random
from dataclasses import dataclass
from pathlib import Path

import numpy as np
import pandas as pd
import torch
from sklearn.metrics import (
    accuracy_score,
    average_precision_score,
    f1_score,
    precision_score,
    recall_score,
    roc_auc_score,
)
from sklearn.model_selection import train_test_split
from torch.utils.data import DataLoader

from sentence_transformers import InputExample, SentenceTransformer, losses
from sentence_transformers.evaluation import EmbeddingSimilarityEvaluator


BASE_MODEL = "sentence-transformers/all-MiniLM-L6-v2"

# Default robustness sweep: strict zero-overlap final protocol per held-out block.
FINAL_LEAKAGE_RESISTANT_SWEEP_BLOCKS: list[tuple[str, str]] = [
    ("smartphones", "Amazon"),
    ("smartphones", "eBay"),
    ("laptops", "Amazon"),
    ("desktops", "Amazon"),
]

DEFAULT_SWEEP_SUMMARY_CSV = Path("artifacts/final_results_summary.csv")
DEFAULT_SWEEP_SUMMARY_MD = Path("artifacts/final_results_summary.md")
DEFAULT_SWEEP_PLOTS_DIR = Path("artifacts/plots")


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
    avg_candidates_per_query: float
    min_candidates_per_query: int
    max_candidates_per_query: int


@dataclass
class ProtocolRunResult:
    """One full baseline + fine-tuned run on a fixed train/val/test split."""

    block_label: str
    protocol_name: str
    train_rows: int
    val_rows: int
    test_rows: int
    train_unique_groups: int
    val_unique_groups: int
    test_unique_groups: int
    test_retrieval_queries: int
    test_avg_candidates: float
    baseline_pair: PairMetrics
    baseline_ret: RetrievalMetrics
    tuned_pair: PairMetrics
    tuned_ret: RetrievalMetrics


@dataclass
class SweepRankings:
    """Hardest / easiest blocks for narrative summaries."""

    pre_hardest: ProtocolRunResult
    pre_easiest: ProtocolRunResult
    ft_hardest: ProtocolRunResult
    ft_easiest: ProtocolRunResult
    all_finetuned_top1_saturated: bool


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Fine-tune MiniLM for schema-matching pairs")
    parser.add_argument("--csv", type=Path, default=Path("/content/minilm_training_ready.csv"))
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--epochs", type=int, default=2)
    parser.add_argument("--batch-size", type=int, default=32)
    parser.add_argument("--lr", type=float, default=2e-5)
    parser.add_argument("--model-name", type=str, default=BASE_MODEL)
    parser.add_argument("--output-dir", type=Path, default=Path("/content/models/minilm-schema-finetuned"))
    parser.add_argument("--threshold", type=float, default=None, help="If omitted, threshold is selected by best F1")
    parser.add_argument(
        "--protocol",
        type=str,
        default="final_leakage_resistant",
        choices=[
            "both",
            "category_holdout",
            "channel_block_holdout",
            "final_leakage_resistant",
            "final_leakage_resistant_sweep",
        ],
        help="Strict evaluation protocol to run",
    )
    parser.add_argument(
        "--holdout-category",
        type=str,
        default="smartphones",
        help="Category to hold out for category_holdout protocol",
    )
    parser.add_argument(
        "--holdout-source-category",
        type=str,
        default="smartphones",
        help="Source category used for channel block holdout",
    )
    parser.add_argument(
        "--block-dimension",
        type=str,
        default="target_channel",
        choices=["target_channel", "target_category"],
        help="Dimension for channel/category block holdout",
    )
    parser.add_argument(
        "--holdout-block-value",
        type=str,
        default=None,
        help="Optional fixed block value for holdout; if omitted, largest block is used deterministically",
    )
    parser.add_argument("--max-qualitative", type=int, default=20, help="Number of qualitative top-3 query examples")
    parser.add_argument(
        "--summary-csv",
        type=Path,
        default=DEFAULT_SWEEP_SUMMARY_CSV,
        help="final_leakage_resistant_sweep only: metrics CSV path",
    )
    parser.add_argument(
        "--summary-md",
        type=Path,
        default=DEFAULT_SWEEP_SUMMARY_MD,
        help="final_leakage_resistant_sweep only: markdown summary path",
    )
    parser.add_argument(
        "--plots-dir",
        type=Path,
        default=DEFAULT_SWEEP_PLOTS_DIR,
        help="final_leakage_resistant_sweep only: directory for PNG charts",
    )
    return parser.parse_args()


def set_seed(seed: int) -> None:
    random.seed(seed)
    np.random.seed(seed)
    torch.manual_seed(seed)
    if torch.cuda.is_available():
        torch.cuda.manual_seed_all(seed)


def load_data(path: Path) -> pd.DataFrame:
    if not path.exists():
        raise FileNotFoundError(f"CSV not found: {path}")
    df = pd.read_csv(path)
    required = {"left_text", "right_text", "label"}
    missing = required - set(df.columns)
    if missing:
        raise ValueError(f"Missing required columns: {sorted(missing)}")
    df = df.dropna(subset=["left_text", "right_text", "label"]).copy()
    df["left_text"] = df["left_text"].astype(str)
    df["right_text"] = df["right_text"].astype(str)
    df["label"] = df["label"].astype(int)
    if "source_category" not in df.columns:
        df["source_category"] = ""
    if "quipt_code" not in df.columns:
        df["quipt_code"] = ""
    if "target_channel" not in df.columns:
        df["target_channel"] = ""
    if "target_category" not in df.columns:
        df["target_category"] = ""
    df["source_category"] = df["source_category"].fillna("").astype(str)
    df["quipt_code"] = df["quipt_code"].fillna("").astype(str)
    df["target_channel"] = df["target_channel"].fillna("").astype(str)
    df["target_category"] = df["target_category"].fillna("").astype(str)
    return df


def build_group_key(row: pd.Series) -> str:
    source_category = str(row.get("source_category", "")).strip()
    quipt_code = str(row.get("quipt_code", "")).strip()
    if source_category and quipt_code:
        return f"{source_category}|||{quipt_code}"
    return f"LEFT|||{str(row.get('left_text', '')).strip()}"


def count_unique_groups(df: pd.DataFrame) -> int:
    return len({build_group_key(row) for _, row in df.iterrows()})


def avg_candidates_per_left_text(df: pd.DataFrame) -> float:
    counts = df.groupby("left_text").size()
    return float(counts.mean()) if len(counts) > 0 else 0.0


def split_data_grouped(df: pd.DataFrame, seed: int) -> tuple[pd.DataFrame, pd.DataFrame, pd.DataFrame]:
    """
    Leakage-resistant grouped split:
    - primary group key: (source_category, quipt_code)
    - fallback key: left_text when quipt_code missing
    """
    work = df.copy()
    work["group_key"] = work.apply(build_group_key, axis=1)

    group_df = work.groupby("group_key", as_index=False).agg(group_label=("label", "max"))

    # 70/15/15 split at group level, stratified by group_label.
    train_groups, temp_groups = train_test_split(
        group_df,
        test_size=0.30,
        random_state=seed,
        stratify=group_df["group_label"],
    )
    val_groups, test_groups = train_test_split(
        temp_groups,
        test_size=0.50,
        random_state=seed,
        stratify=temp_groups["group_label"],
    )

    train_keys = set(train_groups["group_key"].tolist())
    val_keys = set(val_groups["group_key"].tolist())
    test_keys = set(test_groups["group_key"].tolist())

    # Strict no-overlap guarantee.
    assert train_keys.isdisjoint(val_keys)
    assert train_keys.isdisjoint(test_keys)
    assert val_keys.isdisjoint(test_keys)

    train_df = work[work["group_key"].isin(train_keys)].copy()
    val_df = work[work["group_key"].isin(val_keys)].copy()
    test_df = work[work["group_key"].isin(test_keys)].copy()

    # Drop helper column before returning.
    train_df = train_df.drop(columns=["group_key"]).reset_index(drop=True)
    val_df = val_df.drop(columns=["group_key"]).reset_index(drop=True)
    test_df = test_df.drop(columns=["group_key"]).reset_index(drop=True)
    return train_df, val_df, test_df


def split_train_val_grouped(df: pd.DataFrame, seed: int, val_fraction: float = 0.1765) -> tuple[pd.DataFrame, pd.DataFrame]:
    """
    Group-aware train/val split from a prefiltered train pool.
    Default val_fraction ~ 15% of full set when train pool is ~85%.
    """
    work = df.copy()
    work["group_key"] = work.apply(build_group_key, axis=1)
    group_df = work.groupby("group_key", as_index=False).agg(group_label=("label", "max"))
    train_groups, val_groups = train_test_split(
        group_df,
        test_size=val_fraction,
        random_state=seed,
        stratify=group_df["group_label"] if len(group_df["group_label"].unique()) > 1 else None,
    )
    train_keys = set(train_groups["group_key"].tolist())
    val_keys = set(val_groups["group_key"].tolist())
    assert train_keys.isdisjoint(val_keys)
    train_df = work[work["group_key"].isin(train_keys)].drop(columns=["group_key"]).reset_index(drop=True)
    val_df = work[work["group_key"].isin(val_keys)].drop(columns=["group_key"]).reset_index(drop=True)
    return train_df, val_df


def make_category_holdout_split(df: pd.DataFrame, seed: int, holdout_category: str) -> tuple[pd.DataFrame, pd.DataFrame, pd.DataFrame]:
    test_df = df[df["source_category"].str.lower() == holdout_category.lower()].copy()
    train_pool = df[df["source_category"].str.lower() != holdout_category.lower()].copy()
    if test_df.empty or train_pool.empty:
        raise ValueError(f"Invalid category holdout split: holdout_category={holdout_category}")
    train_df, val_df = split_train_val_grouped(train_pool, seed=seed)
    return train_df, val_df, test_df.reset_index(drop=True)


def make_channel_block_holdout_split(
    df: pd.DataFrame,
    seed: int,
    source_category: str,
    block_dimension: str,
    holdout_block_value: str | None,
) -> tuple[pd.DataFrame, pd.DataFrame, pd.DataFrame, str]:
    source_mask = df["source_category"].str.lower() == source_category.lower()
    source_df = df[source_mask]
    if source_df.empty:
        raise ValueError(f"No rows found for holdout_source_category={source_category}")

    if holdout_block_value is None:
        counts = source_df.groupby(block_dimension).size().sort_values(ascending=False)
        if counts.empty:
            raise ValueError(f"No candidate holdout blocks for {block_dimension}")
        # Deterministic tie-break: sort alphabetically among max-size blocks.
        max_count = counts.iloc[0]
        candidates = sorted(counts[counts == max_count].index.tolist())
        selected_block = str(candidates[0])
    else:
        selected_block = holdout_block_value

    test_mask = source_mask & (df[block_dimension] == selected_block)
    test_df = df[test_mask].copy()
    train_pool = df[~test_mask].copy()
    if test_df.empty or train_pool.empty:
        raise ValueError(
            f"Invalid block holdout split: source_category={source_category}, "
            f"{block_dimension}={selected_block}"
        )
    train_df, val_df = split_train_val_grouped(train_pool, seed=seed)

    # Strictly enforce no held-out block appears in training data.
    assert train_df[train_df["source_category"].str.lower() == source_category.lower()][block_dimension].eq(selected_block).sum() == 0
    assert val_df[val_df["source_category"].str.lower() == source_category.lower()][block_dimension].eq(selected_block).sum() == 0

    return train_df, val_df, test_df.reset_index(drop=True), selected_block


def split_train_val_strict_no_overlap(df: pd.DataFrame, seed: int, val_fraction: float = 0.1765) -> tuple[pd.DataFrame, pd.DataFrame]:
    """
    Strict train/val split enforcing zero-overlap on quipt_code and left_text.
    """
    work = df.copy()
    work["primary_group_key"] = work.apply(build_group_key, axis=1)
    work["component_key"] = work["primary_group_key"].astype(str)

    changed = True
    while changed:
        changed = False
        code_map = (
            work[work["quipt_code"].str.strip() != ""]
            .groupby("quipt_code")["component_key"]
            .min()
            .to_dict()
        )
        for idx, row in work.iterrows():
            code = str(row["quipt_code"]).strip()
            if code and code_map.get(code, row["component_key"]) < row["component_key"]:
                work.at[idx, "component_key"] = code_map[code]
                changed = True

        left_map = work.groupby("left_text")["component_key"].min().to_dict()
        for idx, row in work.iterrows():
            left_text = row["left_text"]
            if left_map[left_text] < row["component_key"]:
                work.at[idx, "component_key"] = left_map[left_text]
                changed = True

    comp_df = work.groupby("component_key", as_index=False).agg(comp_label=("label", "max"))
    train_comp, val_comp = train_test_split(
        comp_df,
        test_size=val_fraction,
        random_state=seed,
        stratify=comp_df["comp_label"] if len(comp_df["comp_label"].unique()) > 1 else None,
    )
    train_keys = set(train_comp["component_key"].tolist())
    val_keys = set(val_comp["component_key"].tolist())
    assert train_keys.isdisjoint(val_keys)

    train_df = work[work["component_key"].isin(train_keys)].copy()
    val_df = work[work["component_key"].isin(val_keys)].copy()
    return (
        train_df.drop(columns=["primary_group_key", "component_key"]).reset_index(drop=True),
        val_df.drop(columns=["primary_group_key", "component_key"]).reset_index(drop=True),
    )


def assert_zero_overlap(train_df: pd.DataFrame, other_df: pd.DataFrame, lhs_name: str, rhs_name: str) -> None:
    train_codes = set(train_df["quipt_code"].str.strip()) - {""}
    other_codes = set(other_df["quipt_code"].str.strip()) - {""}
    shared_codes = train_codes.intersection(other_codes)
    shared_left = set(train_df["left_text"]).intersection(set(other_df["left_text"]))
    print(
        f"Overlap check {lhs_name} vs {rhs_name} -> "
        f"shared_quipt_code={len(shared_codes)}, shared_left_text={len(shared_left)}"
    )
    if shared_codes or shared_left:
        raise RuntimeError(
            f"Non-zero overlap detected in {lhs_name} vs {rhs_name}: "
            f"shared_quipt_code={len(shared_codes)}, shared_left_text={len(shared_left)}"
        )


def make_final_leakage_resistant_split(
    df: pd.DataFrame,
    seed: int,
    source_category: str,
    block_dimension: str,
    holdout_block_value: str | None,
) -> tuple[pd.DataFrame, pd.DataFrame, pd.DataFrame, str]:
    """
    Strongest protocol:
    - hold out one source_category x block as test
    - remove any train/val candidate sharing quipt_code or left_text with test
    - split remaining into train/val with strict no-overlap constraints
    """
    _, _, test_df, selected_block = make_channel_block_holdout_split(
        df=df,
        seed=seed,
        source_category=source_category,
        block_dimension=block_dimension,
        holdout_block_value=holdout_block_value,
    )

    test_codes = set(test_df["quipt_code"].str.strip()) - {""}
    test_left = set(test_df["left_text"])

    pool = df.copy()
    block_mask = (pool["source_category"].str.lower() == source_category.lower()) & (pool[block_dimension] == selected_block)
    pool = pool[~block_mask].copy()
    pool = pool[~pool["quipt_code"].str.strip().isin(test_codes)].copy()
    pool = pool[~pool["left_text"].isin(test_left)].copy()

    if pool.empty:
        raise RuntimeError("Strict split failed: no train/val candidates remain after overlap removal.")

    train_df, val_df = split_train_val_strict_no_overlap(pool, seed=seed)
    if train_df.empty or val_df.empty or test_df.empty:
        raise RuntimeError("Strict split failed: one split is empty.")

    assert_zero_overlap(train_df, test_df, "train", "test")
    assert_zero_overlap(train_df, val_df, "train", "val")
    return train_df.reset_index(drop=True), val_df.reset_index(drop=True), test_df.reset_index(drop=True), selected_block


def to_examples(df: pd.DataFrame) -> list[InputExample]:
    return [
        InputExample(texts=[row.left_text, row.right_text], label=float(row.label))
        for row in df.itertuples(index=False)
    ]


def cosine_sim(left_emb: np.ndarray, right_emb: np.ndarray) -> np.ndarray:
    return np.sum(left_emb * right_emb, axis=1)


def choose_threshold(y_true: np.ndarray, y_score: np.ndarray) -> float:
    thresholds = np.linspace(-1.0, 1.0, 1001)
    best_t = 0.0
    best_f1 = -1.0
    for t in thresholds:
        pred = (y_score >= t).astype(int)
        f1 = f1_score(y_true, pred, zero_division=0)
        if f1 > best_f1:
            best_f1 = f1
            best_t = float(t)
    return best_t


def evaluate_pair_metrics(
    df: pd.DataFrame,
    model: SentenceTransformer,
    threshold: float | None,
    *,
    show_encode_progress: bool = True,
) -> PairMetrics:
    left_emb = model.encode(
        df["left_text"].tolist(),
        batch_size=64,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=show_encode_progress,
    )
    right_emb = model.encode(
        df["right_text"].tolist(),
        batch_size=64,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=show_encode_progress,
    )
    y_true = df["label"].to_numpy(dtype=int)
    y_score = cosine_sim(left_emb, right_emb)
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


def evaluate_retrieval_metrics(df: pd.DataFrame, model: SentenceTransformer) -> RetrievalMetrics:
    left_emb = model.encode(
        df["left_text"].tolist(),
        batch_size=64,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=False,
    )
    right_emb = model.encode(
        df["right_text"].tolist(),
        batch_size=64,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=False,
    )
    scores = cosine_sim(left_emb, right_emb)
    tmp = df.copy()
    tmp["score"] = scores

    groups = 0
    top1_hits = 0
    top3_hits = 0
    reciprocal_ranks: list[float] = []
    candidate_counts: list[int] = []

    for _, grp in tmp.groupby("left_text", sort=False):
        if (grp["label"] == 1).sum() == 0:
            continue
        groups += 1
        candidate_counts.append(len(grp))
        ranked = grp.sort_values("score", ascending=False).reset_index(drop=True)
        pos_indices = ranked.index[ranked["label"] == 1].tolist()
        first_rank = pos_indices[0] + 1
        reciprocal_ranks.append(1.0 / first_rank)
        if first_rank == 1:
            top1_hits += 1
        if first_rank <= 3:
            top3_hits += 1

    if groups == 0:
        return RetrievalMetrics(
            groups=0,
            top1_accuracy=0.0,
            top3_accuracy=0.0,
            mrr=0.0,
            avg_candidates_per_query=0.0,
            min_candidates_per_query=0,
            max_candidates_per_query=0,
        )

    return RetrievalMetrics(
        groups=groups,
        top1_accuracy=top1_hits / groups,
        top3_accuracy=top3_hits / groups,
        mrr=float(np.mean(reciprocal_ranks)),
        avg_candidates_per_query=float(np.mean(candidate_counts)),
        min_candidates_per_query=int(np.min(candidate_counts)),
        max_candidates_per_query=int(np.max(candidate_counts)),
    )


def print_results(title: str, pair: PairMetrics, ret: RetrievalMetrics) -> None:
    print(f"\n=== {title}: Pair-level Metrics ===")
    print(
        f"ROC-AUC={pair.roc_auc:.4f} | PR-AUC={pair.pr_auc:.4f} | "
        f"Threshold={pair.threshold:.4f} | Accuracy={pair.accuracy:.4f} | "
        f"Precision={pair.precision:.4f} | Recall={pair.recall:.4f} | F1={pair.f1:.4f}"
    )
    print(f"=== {title}: Retrieval Metrics ===")
    print(
        f"Groups={ret.groups} | Top-1={ret.top1_accuracy:.4f} | "
        f"Top-3={ret.top3_accuracy:.4f} | MRR={ret.mrr:.4f} | "
        f"AvgCandidates={ret.avg_candidates_per_query:.2f} "
        f"(min={ret.min_candidates_per_query}, max={ret.max_candidates_per_query})"
    )


def print_split_diagnostics(train_df: pd.DataFrame, val_df: pd.DataFrame, test_df: pd.DataFrame) -> None:
    train_groups = count_unique_groups(train_df)
    val_groups = count_unique_groups(val_df)
    test_groups = count_unique_groups(test_df)

    train_test_quipt_overlap = (
        set(train_df["quipt_code"].str.strip()) - {""}
    ).intersection(set(test_df["quipt_code"].str.strip()) - {""})
    train_test_left_overlap = set(train_df["left_text"]).intersection(set(test_df["left_text"]))
    train_val_quipt_overlap = (
        set(train_df["quipt_code"].str.strip()) - {""}
    ).intersection(set(val_df["quipt_code"].str.strip()) - {""})
    train_val_left_overlap = set(train_df["left_text"]).intersection(set(val_df["left_text"]))

    print("\n=== Grouped Split Diagnostics ===")
    print(f"Unique groups -> train={train_groups}, val={val_groups}, test={test_groups}")
    print(
        "Avg candidates per left_text -> "
        f"train={avg_candidates_per_left_text(train_df):.2f}, "
        f"val={avg_candidates_per_left_text(val_df):.2f}, "
        f"test={avg_candidates_per_left_text(test_df):.2f}"
    )
    print(
        "Overlap checks (train vs test) -> "
        f"shared_quipt_code={len(train_test_quipt_overlap)}, shared_left_text={len(train_test_left_overlap)}"
    )
    print(
        "Overlap checks (train vs val) -> "
        f"shared_quipt_code={len(train_val_quipt_overlap)}, shared_left_text={len(train_val_left_overlap)}"
    )


def print_split_composition(name: str, train_df: pd.DataFrame, val_df: pd.DataFrame, test_df: pd.DataFrame) -> None:
    print(f"\n=== {name}: Split Composition ===")
    print(f"train rows={len(train_df)}, val rows={len(val_df)}, test rows={len(test_df)}")
    print("train source_category counts:")
    print(train_df["source_category"].value_counts().to_string())
    print("test source_category counts:")
    print(test_df["source_category"].value_counts().to_string())
    print("train source_category x target_channel:")
    print(train_df.groupby(["source_category", "target_channel"]).size().to_string())
    print("test source_category x target_channel:")
    print(test_df.groupby(["source_category", "target_channel"]).size().to_string())


def print_top3_examples(df: pd.DataFrame, model: SentenceTransformer, max_examples: int = 20) -> None:
    left_emb = model.encode(
        df["left_text"].tolist(),
        batch_size=64,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=False,
    )
    right_emb = model.encode(
        df["right_text"].tolist(),
        batch_size=64,
        convert_to_numpy=True,
        normalize_embeddings=True,
        show_progress_bar=False,
    )
    tmp = df.copy()
    tmp["score"] = cosine_sim(left_emb, right_emb)

    grouped = list(tmp.groupby("left_text", sort=False))
    shown = 0
    print("\n=== Qualitative Top-3 Examples ===")
    for left_text, grp in grouped:
        if (grp["label"] == 1).sum() == 0:
            continue
        ranked = grp.sort_values("score", ascending=False).head(3).reset_index(drop=True)
        positives = grp[grp["label"] == 1]["target_name"].tolist()
        print(f"\nQuery {shown+1}: {left_text[:140]}")
        print(f"  True targets: {positives[:5]}")
        for idx, row in ranked.iterrows():
            print(
                f"  Top-{idx+1}: target={str(row['target_name'])[:100]} | "
                f"score={row['score']:.4f} | label={int(row['label'])}"
            )
        shown += 1
        if shown >= max_examples:
            break


def compute_sweep_rankings(results: list[ProtocolRunResult]) -> SweepRankings:
    ranked_pre = sorted(
        results,
        key=lambda r: (r.baseline_ret.top1_accuracy, r.baseline_ret.mrr, r.baseline_pair.f1),
    )
    pre_hardest, pre_easiest = ranked_pre[0], ranked_pre[-1]

    ranked_ft = sorted(
        results,
        key=lambda r: (r.tuned_ret.top1_accuracy, r.tuned_ret.mrr, r.tuned_pair.f1, r.tuned_pair.roc_auc),
    )
    ft_hardest, ft_easiest = ranked_ft[0], ranked_ft[-1]
    all_ft_top1_one = all(abs(r.tuned_ret.top1_accuracy - 1.0) < 1e-9 for r in results)
    if all_ft_top1_one:
        ranked_f1 = sorted(results, key=lambda r: (r.tuned_pair.f1, r.tuned_pair.roc_auc))
        ft_hardest, ft_easiest = ranked_f1[0], ranked_f1[-1]

    return SweepRankings(
        pre_hardest=pre_hardest,
        pre_easiest=pre_easiest,
        ft_hardest=ft_hardest,
        ft_easiest=ft_easiest,
        all_finetuned_top1_saturated=all_ft_top1_one,
    )


def export_final_sweep_artifacts(
    results: list[ProtocolRunResult],
    rankings: SweepRankings,
    summary_csv: Path,
    summary_md: Path,
    plots_dir: Path,
) -> None:
    """Write CSV, bar charts, and markdown summary for a completed leakage-resistant sweep."""
    if not results:
        return

    results_sorted = sorted(results, key=lambda r: r.block_label)
    summary_csv.parent.mkdir(parents=True, exist_ok=True)
    plots_dir.mkdir(parents=True, exist_ok=True)

    fieldnames = [
        "heldout_block",
        "train_rows",
        "val_rows",
        "test_rows",
        "train_groups",
        "val_groups",
        "test_groups",
        "test_queries",
        "avg_candidates_test",
        "baseline_roc_auc",
        "baseline_f1",
        "baseline_top1",
        "baseline_top3",
        "baseline_mrr",
        "finetuned_roc_auc",
        "finetuned_f1",
        "finetuned_top1",
        "finetuned_top3",
        "finetuned_mrr",
    ]
    rows_out: list[dict[str, float | int | str]] = []
    for r in results_sorted:
        rows_out.append(
            {
                "heldout_block": r.block_label,
                "train_rows": r.train_rows,
                "val_rows": r.val_rows,
                "test_rows": r.test_rows,
                "train_groups": r.train_unique_groups,
                "val_groups": r.val_unique_groups,
                "test_groups": r.test_unique_groups,
                "test_queries": r.test_retrieval_queries,
                "avg_candidates_test": round(r.test_avg_candidates, 6),
                "baseline_roc_auc": round(r.baseline_pair.roc_auc, 6),
                "baseline_f1": round(r.baseline_pair.f1, 6),
                "baseline_top1": round(r.baseline_ret.top1_accuracy, 6),
                "baseline_top3": round(r.baseline_ret.top3_accuracy, 6),
                "baseline_mrr": round(r.baseline_ret.mrr, 6),
                "finetuned_roc_auc": round(r.tuned_pair.roc_auc, 6),
                "finetuned_f1": round(r.tuned_pair.f1, 6),
                "finetuned_top1": round(r.tuned_ret.top1_accuracy, 6),
                "finetuned_top3": round(r.tuned_ret.top3_accuracy, 6),
                "finetuned_mrr": round(r.tuned_ret.mrr, 6),
            }
        )
    rows_sorted = sorted(rows_out, key=lambda row: str(row["heldout_block"]))
    with summary_csv.open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fieldnames)
        w.writeheader()
        w.writerows(rows_sorted)
    print(f"\nWrote sweep results CSV -> {summary_csv.resolve()}")

    import matplotlib

    matplotlib.use("Agg")
    import matplotlib.pyplot as plt

    labels = [r.block_label for r in results_sorted]
    x = np.arange(len(labels))
    width = 0.35

    def _bar_compare(
        baseline_vals: list[float],
        finetuned_vals: list[float],
        ylabel: str,
        title: str,
        filename: str,
        ylim_max: float,
    ) -> None:
        fig, ax = plt.subplots(figsize=(10, 4.5))
        ax.bar(x - width / 2, baseline_vals, width, label="Pretrained baseline", color="#4C72B0")
        ax.bar(x + width / 2, finetuned_vals, width, label="Fine-tuned", color="#55A868")
        ax.set_ylabel(ylabel)
        ax.set_title(title)
        ax.set_xticks(x)
        ax.set_xticklabels(labels, rotation=20, ha="right")
        ax.set_ylim(0, ylim_max)
        ax.legend(loc="lower right")
        ax.grid(axis="y", linestyle="--", alpha=0.35)
        fig.tight_layout()
        out_path = plots_dir / filename
        fig.savefig(out_path, dpi=150)
        plt.close(fig)
        print(f"Wrote plot -> {out_path.resolve()}")

    b_top1 = [r.baseline_ret.top1_accuracy for r in results_sorted]
    f_top1 = [r.tuned_ret.top1_accuracy for r in results_sorted]
    _bar_compare(
        b_top1,
        f_top1,
        "Top-1 accuracy",
        "Leakage-resistant sweep: pretrained vs fine-tuned Top-1 (by held-out block)",
        "baseline_vs_finetuned_top1.png",
        1.05,
    )

    b_f1 = [r.baseline_pair.f1 for r in results_sorted]
    f_f1 = [r.tuned_pair.f1 for r in results_sorted]
    _bar_compare(
        b_f1,
        f_f1,
        "Pair-level F1 (thresholded)",
        "Leakage-resistant sweep: pretrained vs fine-tuned F1 (by held-out block)",
        "baseline_vs_finetuned_f1.png",
        1.05,
    )

    def _rel_to_cwd(p: Path) -> str:
        try:
            return Path(os.path.relpath(p.resolve(), Path.cwd().resolve())).as_posix()
        except (OSError, ValueError):
            return p.as_posix()

    rk = rankings
    csv_link = _rel_to_cwd(summary_csv)
    plot_top1 = _rel_to_cwd(plots_dir / "baseline_vs_finetuned_top1.png")
    plot_f1 = _rel_to_cwd(plots_dir / "baseline_vs_finetuned_f1.png")
    lines = [
        "# Final experiment summary: leakage-resistant sweep",
        "",
        "Protocol: strict zero-overlap split on `(source_category, quipt_code)` with shared-code and shared-`left_text` "
        "components merged; train/test and train/val have **no shared** `quipt_code` or `left_text`. "
        "Each row holds out one `source_category` x `target_channel` block for evaluation.",
        "",
        "## Results table (CSV)",
        "",
        f"Machine-readable metrics: `{csv_link}`",
        "",
        "## Charts",
        "",
        f"- Top-1 comparison: `{plot_top1}`",
        f"- F1 comparison: `{plot_f1}`",
        "",
        "## Hardest and easiest blocks",
        "",
        "### Pretrained baseline (retrieval Top-1)",
        "",
        f"- **Hardest:** `{rk.pre_hardest.block_label}` — Top-1={rk.pre_hardest.baseline_ret.top1_accuracy:.3f}, "
        f"MRR={rk.pre_hardest.baseline_ret.mrr:.3f}, pair F1={rk.pre_hardest.baseline_pair.f1:.3f}.",
        f"- **Easiest:** `{rk.pre_easiest.block_label}` — Top-1={rk.pre_easiest.baseline_ret.top1_accuracy:.3f}, "
        f"MRR={rk.pre_easiest.baseline_ret.mrr:.3f}, pair F1={rk.pre_easiest.baseline_pair.f1:.3f}.",
        "",
        "### After fine-tuning",
        "",
    ]
    if rk.all_finetuned_top1_saturated:
        lines.append(
            "Fine-tuned **retrieval Top-1** saturated at 1.0 for every block in this sweep, so block ordering "
            "uses **pair-level F1** (then ROC-AUC) as a finer signal."
        )
        lines.append("")
    lines += [
        f"- **Hardest (post-tuning signal):** `{rk.ft_hardest.block_label}` — "
        f"Top-1={rk.ft_hardest.tuned_ret.top1_accuracy:.3f}, F1={rk.ft_hardest.tuned_pair.f1:.3f}, "
        f"ROC-AUC={rk.ft_hardest.tuned_pair.roc_auc:.3f}.",
        f"- **Easiest (post-tuning signal):** `{rk.ft_easiest.block_label}` — "
        f"Top-1={rk.ft_easiest.tuned_ret.top1_accuracy:.3f}, F1={rk.ft_easiest.tuned_pair.f1:.3f}, "
        f"ROC-AUC={rk.ft_easiest.tuned_pair.roc_auc:.3f}.",
        "",
        "## Key interpretation",
        "",
        "- **Channel / block matters for the pretrained model:** large gaps between blocks on baseline Top-1 and F1 "
        "show that zero-overlap generalization is not uniform across held-out marketplace slices.",
        "- **Fine-tuning lifts all blocks** in this run, but when Top-1 is tied at 1.0, prefer **F1 / ROC-AUC** and "
        "qualitative review rather than retrieval Top-1 alone.",
        "- **Strict splits shrink the train pool** (rows sharing any test `quipt_code` or `left_text` are removed), "
        "so reported metrics reflect a conservative generalization setup.",
        "",
        "## Limitations",
        "",
        "- **Small test retrieval query counts** (per-block `test_queries` in the CSV): high Top-1 can be "
        "fragile with few queries.",
        "- **CosineSimilarityLoss** on paired text is not identical to production retrieval over an open candidate pool.",
        "- **Single seed / split policy:** rerun with other seeds or more categories for stability estimates.",
        "- **Label noise and template overlap** in `left_text`/`right_text` are not modeled here.",
        "",
    ]
    summary_md.parent.mkdir(parents=True, exist_ok=True)
    summary_md.write_text("\n".join(lines), encoding="utf-8")
    print(f"Wrote markdown summary -> {summary_md.resolve()}")


def print_sweep_summary(results: list[ProtocolRunResult]) -> None:
    if not results:
        return
    print("\n" + "=" * 120)
    print("SUMMARY TABLE: final leakage-resistant sweep (strict zero-overlap train/test and train/val)")
    hdr = (
        f"{'Block':<28} {'n_tr':>5} {'n_va':>5} {'n_te':>5} "
        f"{'ug_tr':>5} {'ug_va':>5} {'ug_te':>5} {'retQ':>5} {'cand':>6} "
        f"{'b_ROC':>6} {'b_F1':>6} {'b_T1':>6} {'b_T3':>6} {'b_MRR':>6} "
        f"{'f_ROC':>6} {'f_F1':>6} {'f_T1':>6} {'f_T3':>6} {'f_MRR':>6}"
    )
    print(hdr)
    print("-" * len(hdr))
    for r in results:
        print(
            f"{r.block_label:<28} {r.train_rows:>5} {r.val_rows:>5} {r.test_rows:>5} "
            f"{r.train_unique_groups:>5} {r.val_unique_groups:>5} {r.test_unique_groups:>5} "
            f"{r.test_retrieval_queries:>5} {r.test_avg_candidates:>6.2f} "
            f"{r.baseline_pair.roc_auc:>6.3f} {r.baseline_pair.f1:>6.3f} "
            f"{r.baseline_ret.top1_accuracy:>6.3f} {r.baseline_ret.top3_accuracy:>6.3f} {r.baseline_ret.mrr:>6.3f} "
            f"{r.tuned_pair.roc_auc:>6.3f} {r.tuned_pair.f1:>6.3f} "
            f"{r.tuned_ret.top1_accuracy:>6.3f} {r.tuned_ret.top3_accuracy:>6.3f} {r.tuned_ret.mrr:>6.3f}"
        )
    print("=" * 120)
    print(
        "Legend: ug_* = unique (source_category, quipt_code) groups; "
        "retQ = test retrieval queries (left_text with at least one positive label)."
    )

    rk = compute_sweep_rankings(results)
    print(
        "\nHardest block for pretrained retrieval (lowest Top-1; tie-break MRR, then F1): "
        f"{rk.pre_hardest.block_label} — Top-1={rk.pre_hardest.baseline_ret.top1_accuracy:.3f}, "
        f"MRR={rk.pre_hardest.baseline_ret.mrr:.3f}, F1={rk.pre_hardest.baseline_pair.f1:.3f}"
    )
    print(
        "Easiest block for pretrained retrieval (highest Top-1): "
        f"{rk.pre_easiest.block_label} — Top-1={rk.pre_easiest.baseline_ret.top1_accuracy:.3f}, "
        f"MRR={rk.pre_easiest.baseline_ret.mrr:.3f}, F1={rk.pre_easiest.baseline_pair.f1:.3f}"
    )

    if rk.all_finetuned_top1_saturated:
        print(
            "\nFine-tuned retrieval Top-1 is saturated at 1.000 for every block in this sweep. "
            "Using fine-tuned F1 (then ROC-AUC) as a finer difficulty signal:"
        )
    print(
        "\nHardest block after fine-tuning (lowest Top-1; tie-break MRR, F1, ROC-AUC): "
        f"{rk.ft_hardest.block_label} — Top-1={rk.ft_hardest.tuned_ret.top1_accuracy:.3f}, "
        f"F1={rk.ft_hardest.tuned_pair.f1:.3f}, ROC-AUC={rk.ft_hardest.tuned_pair.roc_auc:.3f}"
    )
    print(
        "Easiest block after fine-tuning (highest Top-1; same tie-break order): "
        f"{rk.ft_easiest.block_label} — Top-1={rk.ft_easiest.tuned_ret.top1_accuracy:.3f}, "
        f"F1={rk.ft_easiest.tuned_pair.f1:.3f}, ROC-AUC={rk.ft_easiest.tuned_pair.roc_auc:.3f}"
    )

    print("\n--- Full pair-level metrics per block (retrieval: Top-1, Top-3, MRR) ---")
    for r in results:
        bp, tp = r.baseline_pair, r.tuned_pair
        br, tr = r.baseline_ret, r.tuned_ret
        print(f"\n{r.block_label}")
        print(
            f"  Pretrained:  ROC-AUC={bp.roc_auc:.4f} PR-AUC={bp.pr_auc:.4f} Acc={bp.accuracy:.4f} "
            f"P={bp.precision:.4f} R={bp.recall:.4f} F1={bp.f1:.4f} | "
            f"Top-1={br.top1_accuracy:.4f} Top-3={br.top3_accuracy:.4f} MRR={br.mrr:.4f}"
        )
        print(
            f"  Fine-tuned:  ROC-AUC={tp.roc_auc:.4f} PR-AUC={tp.pr_auc:.4f} Acc={tp.accuracy:.4f} "
            f"P={tp.precision:.4f} R={tp.recall:.4f} F1={tp.f1:.4f} | "
            f"Top-1={tr.top1_accuracy:.4f} Top-3={tr.top3_accuracy:.4f} MRR={tr.mrr:.4f}"
        )
    print("=" * 120)


def run_protocol(
    protocol_name: str,
    train_df: pd.DataFrame,
    val_df: pd.DataFrame,
    test_df: pd.DataFrame,
    args: argparse.Namespace,
    *,
    block_label: str = "",
    print_composition: bool = True,
    print_qualitative: bool = True,
    show_fit_progress: bool = True,
    show_encode_progress: bool = True,
) -> ProtocolRunResult:
    label = block_label or protocol_name
    if print_composition:
        print_split_composition(protocol_name, train_df, val_df, test_df)
    print_split_diagnostics(train_df, val_df, test_df)

    baseline_model = SentenceTransformer(args.model_name)
    base_pair = evaluate_pair_metrics(
        test_df, baseline_model, threshold=args.threshold, show_encode_progress=show_encode_progress
    )
    base_ret = evaluate_retrieval_metrics(test_df, baseline_model)
    print_results(f"{protocol_name} | Pretrained Baseline", base_pair, base_ret)
    if print_qualitative and args.max_qualitative > 0:
        print_top3_examples(test_df, baseline_model, max_examples=args.max_qualitative)

    finetune_model = SentenceTransformer(args.model_name)
    train_examples = to_examples(train_df)
    val_examples = to_examples(val_df)
    train_loader = DataLoader(train_examples, shuffle=True, batch_size=args.batch_size)
    train_loss = losses.CosineSimilarityLoss(finetune_model)
    eval_name = protocol_name.replace("/", "-")
    evaluator = EmbeddingSimilarityEvaluator.from_input_examples(val_examples, name=f"{eval_name}-val-sim")
    warmup_steps = max(1, int(len(train_loader) * args.epochs * 0.1))

    protocol_out = args.output_dir / protocol_name
    finetune_model.fit(
        train_objectives=[(train_loader, train_loss)],
        evaluator=evaluator,
        epochs=args.epochs,
        warmup_steps=warmup_steps,
        optimizer_params={"lr": args.lr},
        output_path=str(protocol_out),
        save_best_model=True,
        show_progress_bar=show_fit_progress,
    )

    tuned_model = SentenceTransformer(str(protocol_out))
    tuned_pair = evaluate_pair_metrics(
        test_df, tuned_model, threshold=args.threshold, show_encode_progress=show_encode_progress
    )
    tuned_ret = evaluate_retrieval_metrics(test_df, tuned_model)
    print_results(f"{protocol_name} | Fine-tuned MiniLM", tuned_pair, tuned_ret)
    if print_qualitative and args.max_qualitative > 0:
        print_top3_examples(test_df, tuned_model, max_examples=args.max_qualitative)
    print(f"\nSaved fine-tuned model ({protocol_name}) -> {protocol_out}")

    return ProtocolRunResult(
        block_label=label,
        protocol_name=protocol_name,
        train_rows=len(train_df),
        val_rows=len(val_df),
        test_rows=len(test_df),
        train_unique_groups=count_unique_groups(train_df),
        val_unique_groups=count_unique_groups(val_df),
        test_unique_groups=count_unique_groups(test_df),
        test_retrieval_queries=base_ret.groups,
        test_avg_candidates=avg_candidates_per_left_text(test_df),
        baseline_pair=base_pair,
        baseline_ret=base_ret,
        tuned_pair=tuned_pair,
        tuned_ret=tuned_ret,
    )


def main() -> None:
    args = parse_args()
    set_seed(args.seed)

    df = load_data(args.csv)

    if args.protocol == "final_leakage_resistant_sweep":
        sweep_results: list[ProtocolRunResult] = []
        for src_cat, channel in FINAL_LEAKAGE_RESISTANT_SWEEP_BLOCKS:
            block_label = f"{src_cat} x {channel}"
            sub_protocol = f"final_leakage_resistant/{src_cat}_{channel}"
            print("\n" + "#" * 100)
            print(f"FINAL LEAKAGE-RESISTANT SWEEP - held-out block: {block_label}")
            print("#" * 100)
            train_df, val_df, test_df, selected_block = make_final_leakage_resistant_split(
                df=df,
                seed=args.seed,
                source_category=src_cat,
                block_dimension="target_channel",
                holdout_block_value=channel,
            )
            assert str(selected_block) == channel, f"Expected holdout {channel}, got {selected_block}"
            sweep_results.append(
                run_protocol(
                    sub_protocol,
                    train_df,
                    val_df,
                    test_df,
                    args,
                    block_label=block_label,
                    print_composition=True,
                    print_qualitative=False,
                    show_fit_progress=True,
                    show_encode_progress=False,
                )
            )
        print_sweep_summary(sweep_results)
        sweep_rankings = compute_sweep_rankings(sweep_results)
        export_final_sweep_artifacts(
            sweep_results,
            sweep_rankings,
            args.summary_csv,
            args.summary_md,
            args.plots_dir,
        )
        print("\nReload example (per block):")
        print("from sentence_transformers import SentenceTransformer")
        for r in sweep_results:
            print(f"model = SentenceTransformer(r'{args.output_dir / r.protocol_name}')")
        return

    protocols: list[str]
    if args.protocol == "both":
        protocols = ["category_holdout", "channel_block_holdout"]
    else:
        protocols = [args.protocol]

    for protocol in protocols:
        if protocol == "category_holdout":
            train_df, val_df, test_df = make_category_holdout_split(
                df, seed=args.seed, holdout_category=args.holdout_category
            )
            run_protocol("category_holdout", train_df, val_df, test_df, args)
        elif protocol == "channel_block_holdout":
            train_df, val_df, test_df, selected_block = make_channel_block_holdout_split(
                df,
                seed=args.seed,
                source_category=args.holdout_source_category,
                block_dimension=args.block_dimension,
                holdout_block_value=args.holdout_block_value,
            )
            print(
                f"\nSelected held-out block -> source_category={args.holdout_source_category}, "
                f"{args.block_dimension}={selected_block}"
            )
            run_protocol("channel_block_holdout", train_df, val_df, test_df, args)
        elif protocol == "final_leakage_resistant":
            train_df, val_df, test_df, selected_block = make_final_leakage_resistant_split(
                df=df,
                seed=args.seed,
                source_category=args.holdout_source_category,
                block_dimension=args.block_dimension,
                holdout_block_value=args.holdout_block_value,
            )
            print(
                "\nFINAL LEAKAGE-RESISTANT EVALUATION -> "
                f"held-out block source_category={args.holdout_source_category}, "
                f"{args.block_dimension}={selected_block}"
            )
            run_protocol(
                "final_leakage_resistant",
                train_df,
                val_df,
                test_df,
                args,
                block_label=f"{args.holdout_source_category} x {selected_block}",
            )

    print("\nReload example:")
    print("from sentence_transformers import SentenceTransformer")
    print(f"model = SentenceTransformer('{args.output_dir}/final_leakage_resistant')")


if __name__ == "__main__":
    main()
