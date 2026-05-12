# Person 3: Inference Engine & Scoring (Sprint 2 + Sprint 3 ML)

**Role:** Semantic matching, compatibility, XPath resolution, mapping—and **pluggable scoring** (heuristic / ML / hybrid).

---

## Presentation Script (~3–4 min)

> "I'm responsible for the **inference layer** – matching Quipt attributes to channel attributes.
>
> **Sprint 2** built the **heuristic stack**: NormalizationPipeline, SynonymDictionary, WeightedScorer, CompatibilityChecker, XPathResolver, and **MappingEngine**.
>
> **Sprint 3** introduces **IMatchScorer**: the engine no longer hard-codes only the heuristic. Depending on **`config/ml.json`** we register:
>
> - **HeuristicMatchScorer** – same signals as before (rules only).
> - **MlOnlyMatchScorer** – ONNX probability from **FeatureExtractor** + **MlScorer**.
> - **HybridMatchScorer** – blends **ML probability** and **heuristic** with configurable weights (default **0.7 ML / 0.3 heuristic**, normalized).
>
> **FeatureExtractor** builds the **same numeric vector** for training (CSV) and at runtime (ONNX input), so train and serve stay aligned.
>
> **MappingEngine** still: for each target, score every source candidate, pick the best, apply **enum** + **XPath** rules. **NeedsReview** is true if score is below the **engine threshold**, or enum review, or **XPath did not verify** against sample XML—even when hybrid score is high.
>
> **XPathResolver** is unchanged in spirit: multiple patterns, fallback XPath, `Success` false → contributes to NeedsReview and **xpath_warning** in diagnostics."

---

## Code Explanation: IMatchScorer (Sprint 3)

```csharp
// Implemented by HeuristicMatchScorer, MlOnlyMatchScorer, HybridMatchScorer
MatchScoreResult Score(AttributeModel source, AttributeModel target, MatchScoringContext context);
```

- Registered in **`MlServiceCollectionExtensions.AddQuiptMappingMl`** from **`Program.cs`** according to `ml.json` **mode** and **enabled** flag.

---

## Code Explanation: HybridMatchScorer

```csharp
// Weights from config; normalized to sum to 1
final = wM * ml_probability + wH * heuristic_final_score;
// Diagnostics: heuristic_score, ml_probability, hybrid_score, threshold (from ml.json)
```

- If ONNX is missing, hybrid falls back to heuristic-only behavior inside the ML component.

---

## Code Explanation: NormalizationPipeline & WeightedScorer

(Unchanged from Sprint 2 – used inside **HeuristicMatchScorer**.)

- Pipeline: tokenize, abbreviations, synonyms, stemming.
- **WeightedScorer**: token Jaccard, Levenshtein, display overlap, conflict penalties → [0,1].

---

## Code Explanation: CompatibilityChecker & XPathResolver

```csharp
var enumResult = _compatibility.GetEnumCompatibility(sourceAttr, targetAttr);
var xpathResult = _xpathResolver.Resolve(sourceAttr.Key, sampleCatalogXml);
// MappingEngine:
// needsReview = cappedScore < threshold || enumResult.NeedsReview || !xpathResult.Success
```

- **threshold** here is the **numeric argument** to `ComputeMappings` (API default **0.72** unless wired from config—see Person 5).
- **diagnostics["threshold"]** in API responses comes from **ml.json** when hybrid/ML is active (informational for clients).

---

## Code Explanation: MappingEngine (current)

```csharp
var ms = _matchScorer.Score(sourceAttr, targetAttr, ctx);  // heuristic or hybrid/ml
// ...
var xpathResult = _xpathResolver.Resolve(sourceAttr.Key, sampleCatalogXml);
var needsReview = cappedScore < threshold || enumResult.NeedsReview || !xpathResult.Success;
```

- **Rationale** may include `ml=…` and `hybrid=…` when the active scorer adds those diagnostics.

---

## Key Files

- `src/QuiptMapping.Inference/IMatchScorer.cs`
- `src/QuiptMapping.Inference/MappingEngine.cs`
- `src/QuiptMapping.Inference/ServiceCollectionExtensions.cs` (`AddInferenceServices`)
- `src/QuiptMapping.Inference/Compatibility/CompatibilityChecker.cs`
- `src/QuiptMapping.Inference/XPath/XPathResolver.cs`
- `src/QuiptMapping.Ml/HeuristicMatchScorer.cs`
- `src/QuiptMapping.Ml/HybridMatchScorer.cs`
- `src/QuiptMapping.Ml/MlOnlyMatchScorer.cs`
- `src/QuiptMapping.Ml/MlScorer.cs`
- `src/QuiptMapping.Ml/FeatureExtractor.cs`
- `src/QuiptMapping.Ml/MlServiceCollectionExtensions.cs`
- `src/QuiptMapping.Ml/MlConfig.cs`, `MlConfigLoader.cs`
