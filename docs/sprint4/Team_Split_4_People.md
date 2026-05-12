# Sprint 3 -> Sprint 4 Work Split (4 People)

Goal: Split full project narrative across 4 presenters for tomorrow's demo, covering architecture, ML evolution, runtime behavior, and QA/ops.

---

## Person 1 - Architecture, Domain, and API Contract

## Scope

- Project architecture and module boundaries
- Domain model flow (specs -> mappings -> XSLT -> validation)
- API contract evolution from Sprint 3 to Sprint 4

## Key talking points

1. Sprint 3 baseline architecture and API.
2. Sprint 4 extensions:
   - inference metadata in response
   - template-first channel inference when channel spec is absent
   - improved diagnostics richness.
3. Why deterministic profile-based inference is preferred for production.

## Demo proof

- Show one successful API response containing:
  - `mappings`
  - `validation`
  - `warnings`
  - `inference`

---

## Person 2 - Data, Adapters, and Category Coverage

## Scope

- Data sources and adapter parsing behavior
- Multi-category support (desktops, laptops, smartphones)
- Catalog profiles and template inference inputs

## Key talking points

1. Raw/processed data usage in repository.
2. Catalog profiles (`config/catalog_profiles.json`) as deterministic bridge between source and channel templates.
3. Smartphone-focused expansion:
   - category-aware synonyms
   - source/target profile handling.

## Demo proof

- Show profile list endpoint and one profile payload expansion path.

---

## Person 3 - Inference Engine and MiniLM (Core Sprint 4)

## Scope

- Scoring pipeline internals
- ML probability vs MiniLM semantic score
- Hybrid blending and diagnostics explainability
- XPath and source verification improvements

## Key talking points

1. Sprint 3: tabular ML probability.
2. Sprint 4: MiniLM integration and semantic blending.
3. Diagnostics now explain "why" with:
   - `ml_probability`
   - `minilm_semantic_score`
   - `ml_effective`
   - `hybrid_score`
4. XPath robustness and category-aware synonym logic.

## Demo proof

- Show a mapping response with diagnostic fields and explain one candidate end-to-end.

---

## Person 4 - Training, Artifacts, Errors, and Quality Evidence

## Scope

- Dataset/training/evaluation pipeline
- Artifacts and experiment outcomes
- Full error history + mitigation strategy
- Benchmarking and test outcomes

## Key talking points

1. Training pipeline:
   - dataset generation
   - tabular model training (ONNX)
   - MiniLM artifacts/fine-tuned outputs
2. Evidence files:
   - `artifacts/ml/metrics.json`
   - `artifacts/final_results_summary.*`
   - plots in `artifacts/ml` and `artifacts/plots`.
3. Build/runtime issues encountered and fixes:
   - DLL lock errors (`MSB3021/3026/3027`)
   - request-shape/inference errors
   - operational best practices for stable demo runs.

## Demo proof

- Show one metrics artifact and one error->fix timeline slide.

---

## Suggested 12-15 Minute Flow

1. Person 1 (3 min): architecture + API contract.
2. Person 2 (3 min): data + category/profile coverage.
3. Person 3 (4 min): inference logic + MiniLM difference.
4. Person 4 (3-5 min): results + errors + stability plan.

---

## Slide checklist (shared)

- Sprint 3 baseline summary (1 slide)
- Sprint 4 deltas (2 slides)
- ML probability vs MiniLM (1 slide)
- Real response diagnostics walkthrough (1 slide)
- Error log and mitigations (1 slide)
- Team contribution matrix (1 slide)

