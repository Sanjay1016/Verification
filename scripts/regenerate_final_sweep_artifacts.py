"""
Regenerate artifacts/final_results_summary.{csv,md} and artifacts/plots/*.png
from the last fixed sweep (seed=42, default blocks) without re-training.

Re-run `colab_minilm_finetune.py --protocol final_leakage_resistant_sweep` to refresh numbers,
then execute this script again if metrics change.
"""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path


def _load_colab_module() -> object:
    root = Path(__file__).resolve().parents[1]
    path = root / "scripts" / "colab_minilm_finetune.py"
    spec = importlib.util.spec_from_file_location("colab_minilm_finetune", path)
    if spec is None or spec.loader is None:
        raise RuntimeError("Cannot load colab_minilm_finetune.py")
    mod = importlib.util.module_from_spec(spec)
    sys.modules["colab_minilm_finetune"] = mod
    spec.loader.exec_module(mod)
    return mod


def main() -> None:
    cf = _load_colab_module()
    PM, RM, PR = cf.PairMetrics, cf.RetrievalMetrics, cf.ProtocolRunResult

    def pm(roc: float, f1: float) -> object:
        return PM(roc_auc=roc, pr_auc=0.0, threshold=0.0, accuracy=0.0, precision=0.0, recall=0.0, f1=f1)

    def rm(groups: int, t1: float, t3: float, mrr: float) -> object:
        return RM(
            groups=groups,
            top1_accuracy=t1,
            top3_accuracy=t3,
            mrr=mrr,
            avg_candidates_per_query=0.0,
            min_candidates_per_query=0,
            max_candidates_per_query=0,
        )

    # Last sweep output (seed 42, 2 epochs) — update if you re-run the sweep.
    rows: list[PR] = [
        PR(
            block_label="desktops x Amazon",
            protocol_name="final_leakage_resistant/desktops_Amazon",
            train_rows=425,
            val_rows=99,
            test_rows=150,
            train_unique_groups=60,
            val_unique_groups=15,
            test_unique_groups=22,
            test_retrieval_queries=22,
            test_avg_candidates=6.82,
            baseline_pair=pm(0.9622, 0.8116),
            baseline_ret=rm(22, 0.8636, 1.0, 0.9318),
            tuned_pair=pm(0.9989, 0.9677),
            tuned_ret=rm(22, 1.0, 1.0, 1.0),
        ),
        PR(
            block_label="laptops x Amazon",
            protocol_name="final_leakage_resistant/laptops_Amazon",
            train_rows=357,
            val_rows=69,
            test_rows=184,
            train_unique_groups=53,
            val_unique_groups=12,
            test_unique_groups=28,
            test_retrieval_queries=28,
            test_avg_candidates=6.57,
            baseline_pair=pm(0.9869, 0.9143),
            baseline_ret=rm(28, 0.9643, 1.0, 0.9821),
            tuned_pair=pm(0.9960, 0.9610),
            tuned_ret=rm(28, 1.0, 1.0, 1.0),
        ),
        PR(
            block_label="smartphones x Amazon",
            protocol_name="final_leakage_resistant/smartphones_Amazon",
            train_rows=658,
            val_rows=144,
            test_rows=133,
            train_unique_groups=81,
            val_unique_groups=17,
            test_unique_groups=17,
            test_retrieval_queries=17,
            test_avg_candidates=7.82,
            baseline_pair=pm(0.9616, 0.8085),
            baseline_ret=rm(17, 0.8824, 1.0, 0.9314),
            tuned_pair=pm(1.0, 1.0),
            tuned_ret=rm(17, 1.0, 1.0, 1.0),
        ),
        PR(
            block_label="smartphones x eBay",
            protocol_name="final_leakage_resistant/smartphones_eBay",
            train_rows=639,
            val_rows=159,
            test_rows=105,
            train_unique_groups=80,
            val_unique_groups=18,
            test_unique_groups=17,
            test_retrieval_queries=17,
            test_avg_candidates=6.18,
            baseline_pair=pm(0.2503, 0.3529),
            baseline_ret=rm(17, 0.0, 0.2353, 0.2604),
            tuned_pair=pm(1.0, 1.0),
            tuned_ret=rm(17, 1.0, 1.0, 1.0),
        ),
    ]

    rankings = cf.compute_sweep_rankings(rows)
    root = Path(__file__).resolve().parents[1]
    cf.export_final_sweep_artifacts(
        rows,
        rankings,
        root / "artifacts" / "final_results_summary.csv",
        root / "artifacts" / "final_results_summary.md",
        root / "artifacts" / "plots",
    )


if __name__ == "__main__":
    main()
