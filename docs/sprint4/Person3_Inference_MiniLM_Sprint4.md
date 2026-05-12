# Person 3: Inference Engine, Hybrid Scoring, and MiniLM (Sprint 4)

**Role:** Explain scoring math, diagnostics, XPath robustness, and review logic.

---

## What to Say (3-4 min)

1. Sprint 3 introduced ML probability; Sprint 4 adds MiniLM semantic scoring.
2. Hybrid now blends heuristic + tabular ML + MiniLM signal.
3. Diagnostics expose full reasoning chain for each selected mapping.
4. XPath verification became more robust for real-world Quipt XML structures.
5. `NeedsReview` now follows threshold logic directly.

---

## Code Parts to Discuss (and where)

## A) Hybrid scoring formula and MiniLM blend

- Main hybrid formula:
  - File: `src/QuiptMapping.Ml/HybridMatchScorer.cs`
- MiniLM engine + text pair construction:
  - `src/QuiptMapping.Ml/MiniLmService.cs`
  - `src/QuiptMapping.Ml/MiniLmOnnxEngine.cs`
  - `src/QuiptMapping.Ml/MiniLmPairTextBuilder.cs`
- Runtime configuration:
  - `config/ml.json`

## B) Heuristic score composition

- Weighted score components and weights:
  - File: `src/QuiptMapping.Inference/Scoring/WeightedScorer.cs`
- Type/enum compatibility multipliers:
  - File: `src/QuiptMapping.Inference/Compatibility/CompatibilityChecker.cs`
- Heuristic scorer wrapper:
  - File: `src/QuiptMapping.Inference/HeuristicMatchScorer.cs`

## C) Mapping decision and NeedsReview logic

- Candidate ranking and final decision:
  - File: `src/QuiptMapping.Inference/MappingEngine.cs`
- Updated rule:
  - `NeedsReview = (decisionScore < decisionThreshold)`  
    (hybrid score + threshold when available)

## D) XPath resolver improvements

- Typed value selectors + multi-node checks + fallback behavior:
  - File: `src/QuiptMapping.Inference/XPath/XPathResolver.cs`

---

## Diagnostics Fields to Show in Demo

- `ml_probability`
- `minilm_cosine`
- `minilm_semantic_score`
- `ml_effective`
- `hybrid_score`
- `threshold`
- `synonym_category_key`
- optional `xpath_warning`

---

## Key Sprint 4 Message for Person 3

Sprint 4 made scoring both **smarter** and **more explainable**:
- better semantic generalization via MiniLM,
- clearer diagnostics,
- stronger verification of source extraction paths.

