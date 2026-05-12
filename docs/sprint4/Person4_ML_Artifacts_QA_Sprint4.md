# Person 4: ML Pipeline, Artifacts, Errors, and QA (Sprint 4)

**Role:** Present measurable results, training artifacts, error history, and quality validation.

---

## What to Say (3-4 min)

1. Sprint 3 gave us the supervised ML pipeline and ONNX runtime.
2. Sprint 4 expanded semantic capability and evaluation artifacts (MiniLM + fine-tuned variants).
3. We tracked and resolved major build/runtime issues systematically.
4. Quality is supported by tests, benchmarks, and artifact outputs.

---

## Code and Pipeline Parts to Discuss (and where)

## A) Dataset and model pipeline

- Dataset builder:
  - `src/QuiptMapping.DatasetTool/Program.cs`
  - `src/QuiptMapping.Ml/DatasetBuilder.cs`
- Feature extraction consistency:
  - `src/QuiptMapping.Ml/FeatureExtractor.cs`
- ML runtime scorer:
  - `src/QuiptMapping.Ml/MlScorer.cs`

## B) Runtime wiring and mode control

- ML config load and service registration:
  - `src/QuiptMapping.Api/Program.cs`
  - `src/QuiptMapping.Ml/MlServiceCollectionExtensions.cs`
  - `src/QuiptMapping.Ml/MlConfigLoader.cs`
- Config file:
  - `config/ml.json`

## C) Test and benchmark coverage

- Integration/API tests:
  - `tests/QuiptMapping.Tests/Integration/*`
- Benchmark tests:
  - `tests/QuiptMapping.Tests/Benchmark/*`
- Inference unit tests:
  - `tests/QuiptMapping.Tests/Inference/*`

---

## Artifacts to Show (evidence)

## Tabular ML

- `artifacts/ml/metrics.json`
- `artifacts/ml/confusion_matrix.png`
- `artifacts/ml/learning_curve.png`
- `artifacts/ml/roc_curve.png`
- `artifacts/ml/pr_curve.png`

## MiniLM / fine-tuning

- `artifacts/minilm/*`
- `artifacts/minilm-schema-finetuned/*`
- `artifacts/final_results_summary.md`
- `artifacts/final_results_summary.csv`
- `artifacts/plots/baseline_vs_finetuned_top1.png`
- `artifacts/plots/baseline_vs_finetuned_f1.png`

---

## Errors and Fixes to Present

Use:
- `docs/sprint4/Build_and_Runtime_Errors_Log.md`

Highlight:
1. DLL lock build failures (`MSB3021/3026/3027`) from running API during Release build.
2. Request-shape and missing-spec errors during inference path work.
3. XPath fallback warning handling and verification improvements.

---

## Key Sprint 4 Message for Person 4

Sprint 4 is not just feature growth; it is **evidence-backed engineering**:
- measurable artifacts,
- tested behaviors,
- and documented operational fixes for stable delivery/demo.

