# Sprint 3 to Sprint 4 - Master PPT Script

Use this as the direct source for PPT creation.

---

## Slide 1 - Title

**Title:** Quipt Mapping System - Sprint 3 to Sprint 4 Evolution  
**Objective:** Introduce scope, value, and timeline.  
**Bullets:**
- Project: Quipt -> Channel attribute mapping + XSLT generation + validation
- Sprint 3: ML probability and hybrid scoring foundation
- Sprint 4: MiniLM semantic scoring, robustness, and inference improvements
- Presentation goal: architecture, results, errors, and readiness
**Visual:** System logo + pipeline banner (Specs -> Mapping -> XSLT -> Validation)
**Speaker notes:**
Explain this is an engineering-progress presentation, not only a feature demo. Set expectation that every claim will be linked to code/docs/artifacts.

---

## Slide 2 - Problem and Baseline

**Title:** Problem We Solve  
**Objective:** Clarify business and technical challenge.  
**Bullets:**
- Source schema (Quipt) and channel schema (Amazon/eBay) differ in keys and semantics
- Need automated source-target attribute mapping
- Need explainable confidence for review workflows
- Need executable transformation output (XSLT 1.0) and validation safety
**Visual:** Example pair table (`RAMSIZE -> RAM_Size`, `GENERICCOLOR -> Color`)
**Speaker notes:**
Highlight that this is a mapping + transformation system, not only a classifier.

---

## Slide 3 - Sprint 3 Recap

**Title:** Sprint 3 Foundation  
**Objective:** Show what existed before Sprint 4.  
**Bullets:**
- Added supervised tabular ML pipeline (ONNX model for runtime inference)
- Added hybrid scorer (heuristic + ML)
- Added training pipeline (`dataset`, `train`, `evaluate`, `benchmark`)
- Added ML diagnostics in API responses (`ml_probability`, `hybrid_score`, `threshold`)
**Visual:** "Sprint 2 heuristic" -> "Sprint 3 heuristic + ML"
**Speaker notes:**
Reference `docs/Sprint3_Overview.md`.

---

## Slide 4 - Sprint 4 Delta Summary

**Title:** What Sprint 4 Added  
**Objective:** Summarize net new value.  
**Bullets:**
- MiniLM semantic score integrated into hybrid path
- Category-aware synonym and diagnostics improvements
- XPath resolver hardening for real Quipt XML typed values
- Template-first channel inference when `channelSpec` is missing
- Smartphone quality-focused mapping enhancements
**Visual:** Delta checklist with green check marks
**Speaker notes:**
Reference `docs/sprint4/Sprint4_Overview_and_ChangeLog.md`.

---

## Slide 5 - Architecture (Current)

**Title:** Current End-to-End Architecture  
**Objective:** Explain module responsibilities.  
**Bullets:**
- Adapters parse source/channel specs into canonical domain models
- Inference engine scores candidate mappings
- XsltGen generates transform from selected mappings
- Validation compiles/applies XSLT against sample XML
- API orchestrates and returns mappings + diagnostics + warnings + inference metadata
**Visual:** Layered architecture diagram using:
`Api -> Adapters -> Inference(+ML/MiniLM) -> XsltGen -> Validation`
**Speaker notes:**
Mention key projects: `QuiptMapping.Api`, `Adapters`, `Inference`, `Ml`, `XsltGen`, `Validation`.

---

## Slide 6 - Scoring Formula (Core)

**Title:** Hybrid Score Formula  
**Objective:** Show exact runtime math.  
**Bullets:**
- `ml_effective = (1 - minilmHybridWeight) * ml_probability + minilmHybridWeight * minilm_semantic_score`
- `hybrid_score = hybridWeightMl * ml_effective + hybridWeightHeuristic * heuristic_score`
- From `config/ml.json`:
  - `hybridWeightMl = 0.7`
  - `hybridWeightHeuristic = 0.3`
  - `minilmHybridWeight = 0.45`
  - `threshold = 0.75`
**Visual:** Formula box + weighted flow arrows
**Speaker notes:**
Cite `src/QuiptMapping.Ml/HybridMatchScorer.cs` and `config/ml.json`.

---

## Slide 7 - ML Probability vs MiniLM

**Title:** ML Probability vs MiniLM - Why Both  
**Objective:** Explain complementary strengths.  
**Bullets:**
- ML probability: learns from engineered tabular features
- MiniLM: semantic embedding similarity from text meaning
- Hybrid branch blends both to reduce over-reliance on one signal
- Diagnostics expose each component (`ml_probability`, `minilm_semantic_score`, `ml_effective`)
**Visual:** Side-by-side comparison table
**Speaker notes:**
Reference `docs/sprint4/ML_Probability_vs_MiniLM.md`.

---

## Slide 8 - Heuristic Criteria and Weights

**Title:** Heuristic Score Composition  
**Objective:** Show explainable non-ML contribution.  
**Bullets:**
- If display names available:
  - `0.35 * keyOverlap + 0.50 * displayOverlap + 0.15 * keyLevenshtein`
- Otherwise:
  - `0.60 * keyOverlap + 0.40 * keyLevenshtein`
- Compatibility multipliers: datatype + enum
- Conflict penalty for mismatched concept groups
**Visual:** Heuristic formula card
**Speaker notes:**
Cite `src/QuiptMapping.Inference/Scoring/WeightedScorer.cs` and `CompatibilityChecker.cs`.

---

## Slide 9 - NeedsReview Logic (Updated)

**Title:** NeedsReview Decision Rule  
**Objective:** Clarify review semantics after latest change.  
**Bullets:**
- New rule: `needsReview = (decisionScore < decisionThreshold)`
- Uses `hybrid_score` + `threshold` diagnostics when present
- Falls back to mapped score + engine threshold if diagnostics absent
- No longer forced by enum/XPath warnings alone
**Visual:** Before/after rule comparison
**Speaker notes:**
Cite `src/QuiptMapping.Inference/MappingEngine.cs`.

---

## Slide 10 - XPath Reliability Improvements

**Title:** XPath Resolver Hardening  
**Objective:** Explain how fallback warnings were reduced.  
**Bullets:**
- Supports typed value nodes under `Value` (`string`, `int`, `long`, `boolean`, `double`, `dateTime`, `decimal`)
- Multi-node probing instead of single-node assumption
- Better handling of nil/empty values
- Improves real-world extraction confidence from sample XML
**Visual:** Old vs new XPath pattern examples
**Speaker notes:**
Cite `src/QuiptMapping.Inference/XPath/XPathResolver.cs`.

---

## Slide 11 - Category-Specific Quality Work

**Title:** Category-Aware Enhancements  
**Objective:** Show domain-level mapping quality improvements.  
**Bullets:**
- Category-scoped synonyms for desktops/laptops/smartphones
- Improved diagnostics with source category context
- Smartphone-specific mapping behavior refinements
- Better consistency in source-target semantic interpretation
**Visual:** Category matrix with key synonym groups
**Speaker notes:**
Cite `config/synonyms.json` and `SynonymDictionary.cs`.

---

## Slide 12 - Missing channelSpec Handling

**Title:** Template-First Inference (Deterministic)  
**Objective:** Explain resilient request handling.  
**Bullets:**
- If `channelSpec` missing, infer from local catalog profiles
- Inputs: source spec id/category + optional marketplace hint
- Returns inference metadata (`strategy`, `catalogProfileKey`, `confidence`)
- Keeps runtime deterministic and auditable
**Visual:** Decision tree for request handling
**Speaker notes:**
Cite `CatalogProfileRegistry.cs` + `MappingController.cs`.

---

## Slide 13 - Artifact Evidence: Sprint 3 ML

**Title:** ML Training Evidence (Tabular ONNX)  
**Objective:** Present objective metrics from artifacts.  
**Bullets:**
- `artifacts/ml/metrics.json`:
  - `n_rows=800`, `pos=40`, `neg=760`
  - selected model: `logistic_regression`
- Recorded metrics and confusion matrix in artifact outputs
- Generated plots:
  - `confusion_matrix.png`, `learning_curve.png`, `roc_curve.png`, `pr_curve.png`
**Visual:** Small metric table + plot thumbnails
**Speaker notes:**
Stress reproducibility via committed artifact paths.

---

## Slide 14 - Artifact Evidence: MiniLM / Fine-tuning

**Title:** MiniLM and Fine-Tuned Results  
**Objective:** Show Sprint 4 experiment outcomes.  
**Bullets:**
- Runtime MiniLM artifacts under `artifacts/minilm/*`
- Fine-tuned model families under `artifacts/minilm-schema-finetuned/*`
- Summary files:
  - `artifacts/final_results_summary.md`
  - `artifacts/final_results_summary.csv`
- Comparison charts:
  - `artifacts/plots/baseline_vs_finetuned_top1.png`
  - `artifacts/plots/baseline_vs_finetuned_f1.png`
**Visual:** Before/after chart snapshots
**Speaker notes:**
Use conservative interpretation and mention split protocol from summary markdown.

---

## Slide 15 - Demo Flow (Live/API)

**Title:** Demo Execution Flow  
**Objective:** Show exactly what happens in API request/response.  
**Bullets:**
- POST `/api/Mapping/generate` with source spec (+ optional channel spec)
- Engine computes mappings and diagnostics
- XSLT generated and validated in same response
- Output includes warnings and inference metadata
**Visual:** Sequence diagram (Request -> Mapping -> XSLT -> Validation -> Response)
**Speaker notes:**
Mention practical demo tip: use real `sampleCatalogXml`, not placeholders.

---

## Slide 16 - Errors and Fixes Timeline

**Title:** Build and Runtime Issues We Solved  
**Objective:** Demonstrate engineering maturity.  
**Bullets:**
- Frequent DLL lock errors (`MSB3021/3026/3027`) from running API during Release builds
- Request-shape and missing-spec errors mitigated with better inference and hints
- XPath fallback diagnostic issues reduced via resolver hardening
- Process improvements: separate terminals/configs for API vs tests
**Visual:** Timeline from issue -> root cause -> fix
**Speaker notes:**
Reference `docs/sprint4/Build_and_Runtime_Errors_Log.md`.

---

## Slide 17 - Team Split (4 People)

**Title:** Team Execution Plan (Presentation Roles)  
**Objective:** Show complete ownership and handoff.  
**Bullets:**
- Person 1: Architecture + Domain + API contract
- Person 2: Data/Adapters + category/profile handling
- Person 3: Inference + scoring formulas + MiniLM internals
- Person 4: Training artifacts + errors + QA/benchmark evidence
**Visual:** Responsibility matrix
**Speaker notes:**
Reference `docs/sprint4/Team_Split_4_People.md`.

---

## Slide 18 - Final Summary and Next Steps

**Title:** Conclusion  
**Objective:** Close with impact and roadmap.  
**Bullets:**
- Sprint 3 built ML foundation; Sprint 4 improved semantic robustness and reliability
- Hybrid scoring now combines heuristic + ML + MiniLM with explainable diagnostics
- Build/runtime robustness improved with documented mitigation patterns
- Next: threshold consistency audits, expanded category coverage, larger holdout evaluation
**Visual:** "Before vs After" summary panel
**Speaker notes:**
Invite questions on formulas, artifacts, and production-readiness decisions.

---

# Backup Slides

## Backup A - Key Config Snapshot
- `config/ml.json` important keys and runtime effect.

## Backup B - Endpoint Reference
- `POST /api/Mapping/generate`
- `GET /api/CatalogProfiles`
- `GET /api/Ml/status`

## Backup C - Repro Commands
- `.\run.ps1 dataset`
- `.\run.ps1 train`
- `.\run.ps1 evaluate`
- `.\run.ps1 benchmark`
- `.\run.ps1 api`

---

# 60-Second Opening Script

"Today we are presenting the technical evolution from Sprint 3 to Sprint 4 of our Quipt Mapping platform. Sprint 3 introduced a supervised ML foundation using ONNX and hybrid scoring. Sprint 4 builds on this by integrating MiniLM semantic intelligence, improving XPath reliability, adding category-aware behavior, and strengthening API resilience when channel specs are missing. We will walk through architecture, formulas, artifact-backed results, real errors we faced and fixed, and a clear team ownership model."

# 90-Second Closing Script

"In summary, Sprint 3 gave us a data-driven mapping engine; Sprint 4 made it production-strong with semantic depth and better robustness. We now combine heuristic signals, tabular ML probability, and MiniLM semantic similarity into an explainable hybrid score. We improved mapping diagnostics, tightened XML path verification, and documented operational issues with concrete fixes. Our artifact trail supports the results, and our team split ensures full ownership across architecture, data, inference, and quality. We are ready to demonstrate and discuss extension paths for broader category coverage and long-term stability."

# 10 Likely Questions with Answers

1. **Why use both ML probability and MiniLM?**  
   They capture different signals: engineered feature confidence vs semantic text similarity. Hybrid blending improves robustness.

2. **How is final score computed?**  
   `hybrid = wMl * ml_effective + wH * heuristic`, with `ml_effective` blending ML probability and MiniLM score.

3. **What are current weights?**  
   `hybridWeightMl=0.7`, `hybridWeightHeuristic=0.3`, `minilmHybridWeight=0.45`.

4. **How do you explain a bad mapping?**  
   Diagnostics expose token overlap, Levenshtein, ML probability, MiniLM semantic score, effective ML, final hybrid score, and threshold.

5. **What changed in NeedsReview?**  
   It now follows threshold decision score logic (hybrid score vs threshold when available).

6. **Why did builds fail repeatedly?**  
   Running API held DLL locks during Release rebuilds, causing MSB3021/3026/3027 errors.

7. **How did you fix those build issues?**  
   Separate run/build modes, stop API before Release rebuild, and use focused Debug tests during active API runs.

8. **How do you handle missing channel specs?**  
   Template-first inference from local catalog profiles, with returned inference metadata.

9. **Are results reproducible?**  
   Yes, with committed configs, scripts, and artifacts (`metrics.json`, summary CSV/MD, plots).

10. **What is next after Sprint 4?**  
    Expand category coverage, enforce threshold consistency across all surfaces, and broaden holdout evaluations.

