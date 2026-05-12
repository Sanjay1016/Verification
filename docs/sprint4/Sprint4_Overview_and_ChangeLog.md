# Sprint 4 Overview and Change Log

## 1) Executive Summary

Sprint 4 extends Sprint 3 from "heuristic + tabular ML" into a stronger semantic mapping stack by adding MiniLM-based signal blending, category-aware behavior, better XPath verification, and template-driven channel inference for missing channel specs.

Primary Sprint 4 outcomes:

1. Better semantic scoring via MiniLM in hybrid mode.
2. More reliable diagnostics and category awareness.
3. Stronger XPath verification against real Quipt XML structures.
4. Better API resilience when `channelSpec` is omitted (template-first inference).

---

## 2) What Sprint 3 already had (baseline)

Sprint 3 delivered:

- Tabular supervised model exported to ONNX (`artifacts/ml/model.onnx`)
- ML probability diagnostics (`ml_probability`)
- Hybrid scoring (`hybridWeightMl`, `hybridWeightHeuristic`)
- Dataset tool + training pipeline + metrics and plots in `artifacts/ml`

Reference: `docs/Sprint3_Overview.md`

---

## 3) What Sprint 4 added

## 3.1 MiniLM in production scoring

- Enabled MiniLM settings in `config/ml.json`:
  - `minilmEnabled`
  - `minilmModelPath`
  - `minilmVocabPath`
  - `minilmMaxLength`
  - `minilmHybridWeight`
- Hybrid scorer now blends:
  - tabular ML probability
  - MiniLM semantic score (cosine -> [0,1] semantic score)
  - heuristic score

Resulting diagnostics include:

- `minilm_cosine`
- `minilm_semantic_score`
- `ml_effective`
- `hybrid_score`

## 3.2 Category-aware scoring improvements

- Synonym dictionary was expanded to support category buckets (desktops/laptops/smartphones).
- Scoring pipeline now threads source category into normalization/synonym checks.
- Diagnostics now include `synonym_category_key` and source spec context (`source_spec_id`).

## 3.3 XPath reliability improvements

- XPath resolution now supports typed value children under `Value`, not only `string`.
- Resolution checks multiple matching nodes and value content.
- Added safer fallback and stronger verification behavior so diagnostics reflect true source-XML coverage.

## 3.4 Smartphone-specific mapping quality work

- Added smartphone-oriented synonyms and mapping behavior for key fields.
- Added color preference logic for smartphone color mapping (primary source behavior between exact/generic color fields).
- Added integration scenario tests to report smartphone mapping quality and unresolved fields.

## 3.5 ChannelSpec missing: template-first inference

- API now supports channel template inference from local catalog profiles when `channelSpec` is missing.
- Inputs:
  - `inferenceMode: "template-first"` (or `off`)
  - optional `marketplaceHint`
- Output includes inference metadata:
  - `inferredChannelSpec`
  - `strategy`
  - `catalogProfileKey`
  - `confidence`

This keeps runtime deterministic (local profile-driven), which is consistent with project constraints.

---

## 4) Artifacts and results produced

## 4.1 Tabular ML artifacts

From `artifacts/ml/metrics.json`:

- Rows: `800` (40 positive / 760 negative)
- Selected model: `logistic_regression`
- Cross-val metric: ROC-AUC
- Reported train/test metrics at evaluated thresholds are 1.0 in this dataset run

Plots and eval outputs:

- `artifacts/ml/confusion_matrix.png`
- `artifacts/ml/learning_curve.png`
- `artifacts/ml/roc_curve.png`
- `artifacts/ml/pr_curve.png`

## 4.2 MiniLM and fine-tuning artifacts

Present under:

- `artifacts/minilm/*` (runtime ONNX + vocab files)
- `artifacts/minilm_opt*/*` (optimized variants)
- `artifacts/minilm-schema-finetuned/*` (fine-tuned model families and evaluations)

Final summary files:

- `artifacts/final_results_summary.md`
- `artifacts/final_results_summary.csv`
- comparison plots in `artifacts/plots/`

## 4.3 Colab note

MiniLM training/fine-tuning workflow included Colab experimentation during Sprint 4 execution.  
No notebook (`.ipynb`) is currently tracked inside this repository; if needed for presentation, add/export the Colab notebook link or an exported notebook file.

---

## 5) Final runtime architecture after Sprint 4

1. Parse source and target specs.
2. If `channelSpec` missing and `inferenceMode=template-first`, infer template from local catalog profiles.
3. Score mappings using hybrid pipeline (heuristic + ML + MiniLM, based on config).
4. Resolve/verify XPath against sample XML.
5. Generate XSLT.
6. Validate XSLT compile/transform.
7. Return mappings + diagnostics + warnings + inference metadata.

---

## 6) Important development note (external AI fallback)

During implementation experiments, external LLM fallback paths were prototyped, but they were removed from final runtime due to complexity/risk and to keep deterministic behavior.

Current final behavior in code: local template-first inference only (no external AI dependency for template selection).

