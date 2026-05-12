# Final experiment summary: leakage-resistant sweep

Protocol: strict zero-overlap split on `(source_category, quipt_code)` with shared-code and shared-`left_text` components merged; train/test and train/val have **no shared** `quipt_code` or `left_text`. Each row holds out one `source_category` x `target_channel` block for evaluation.

## Results table (CSV)

Machine-readable metrics: `artifacts/final_results_summary.csv`

## Charts

- Top-1 comparison: `artifacts/plots/baseline_vs_finetuned_top1.png`
- F1 comparison: `artifacts/plots/baseline_vs_finetuned_f1.png`

## Hardest and easiest blocks

### Pretrained baseline (retrieval Top-1)

- **Hardest:** `smartphones x eBay` — Top-1=0.000, MRR=0.260, pair F1=0.353.
- **Easiest:** `laptops x Amazon` — Top-1=0.964, MRR=0.982, pair F1=0.914.

### After fine-tuning

Fine-tuned **retrieval Top-1** saturated at 1.0 for every block in this sweep, so block ordering uses **pair-level F1** (then ROC-AUC) as a finer signal.

- **Hardest (post-tuning signal):** `laptops x Amazon` — Top-1=1.000, F1=0.961, ROC-AUC=0.996.
- **Easiest (post-tuning signal):** `smartphones x eBay` — Top-1=1.000, F1=1.000, ROC-AUC=1.000.

## Key interpretation

- **Channel / block matters for the pretrained model:** large gaps between blocks on baseline Top-1 and F1 show that zero-overlap generalization is not uniform across held-out marketplace slices.
- **Fine-tuning lifts all blocks** in this run, but when Top-1 is tied at 1.0, prefer **F1 / ROC-AUC** and qualitative review rather than retrieval Top-1 alone.
- **Strict splits shrink the train pool** (rows sharing any test `quipt_code` or `left_text` are removed), so reported metrics reflect a conservative generalization setup.

## Limitations

- **Small test retrieval query counts** (per-block `test_queries` in the CSV): high Top-1 can be fragile with few queries.
- **CosineSimilarityLoss** on paired text is not identical to production retrieval over an open candidate pool.
- **Single seed / split policy:** rerun with other seeds or more categories for stability estimates.
- **Label noise and template overlap** in `left_text`/`right_text` are not modeled here.
