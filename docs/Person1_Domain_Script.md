# Person 1: Domain Models & Architecture

**Role:** Domain models and overall pipeline architecture.

---

## Presentation Script (~2–3 min)

> "I'm responsible for the **domain models and overall architecture**.
>
> We use a **modular monolith**: Api, Domain, Adapters, Inference, **Ml** (Sprint 3), XsltGen, Validation, DatasetTool, and Tests. The **Domain project** holds the canonical models used by all modules.
>
> Core models:
> - **CategoryModel** – category with Id, Name, and Attributes.
> - **AttributeModel** – Key, DisplayName, DataType, Required, EnumValues, Unit.
> - **MappingCandidate** – SourceKey→TargetKey, Score 0–1, Rationale, SourceXPath, NeedsReview, and optional **Diagnostics** for explainability.
> - **MappingResult** – Selected, UnmappedSource, UnmappedRequiredTarget.
> - **ValidationReport** – XsltCompiles, TransformSucceeded, Errors.
>
> **Sprint 2** added **Diagnostics** on MappingCandidate – score components like token_overlap, levenshtein, synonym_hit.
>
> **Sprint 3** extends Diagnostics when ML/hybrid is on: **ml_probability**, **heuristic_score**, **hybrid_score**, **threshold** (from `config/ml.json`), plus existing fields. The **Score** on the candidate is the final score from the active **IMatchScorer** (heuristic, ML-only, or hybrid blend)."

---

## Code Explanation: CategoryModel

```csharp
public class CategoryModel
{
    public required string Id { get; init; }
    public string? Name { get; init; }
    public required IReadOnlyList<AttributeModel> Attributes { get; init; }
}
```

- `required` enforces initialization.
- `init` keeps models immutable.
- Used for both Quipt and channel specs.

---

## Code Explanation: AttributeModel

```csharp
public required string Key { get; init; }          // "RAMSIZE", "RAM_Size"
public string? DisplayName { get; init; }          // "RAM Size"
public AttributeDataType DataType { get; init; }   // String, Number, Bool, Date
public bool Required { get; init; }
public IReadOnlyList<string>? EnumValues { get; init; }
public string? Unit { get; init; }                // "GB", "inches"
```

- Key is used for similarity and XPath.
- DataType and EnumValues drive compatibility checks.

---

## Code Explanation: MappingCandidate

```csharp
public required string SourceKey { get; init; }
public required string TargetKey { get; init; }
public double Score { get; init; }        // 0–1: final score from IMatchScorer (heuristic or hybrid/ml)
public string? Rationale { get; init; }  // e.g. token_overlap; ml=…; hybrid=…
public string? SourceXPath { get; init; }
public bool NeedsReview { get; init; }   // score vs engine threshold, enum, or XPath not verified
public IReadOnlyDictionary<string, object>? Diagnostics { get; init; }
```

- One best mapping per target attribute (from MappingEngine).
- **NeedsReview** is true if: final score below the threshold passed into the engine, **or** enum compatibility flags review, **or** XPath could not be verified against sample XML (`xpath_warning` may appear).
- **Diagnostics** – Sprint 2: token_overlap, levenshtein, etc. Sprint 3 (hybrid): add **ml_probability**, **heuristic_score**, **hybrid_score**, **threshold**; optional **xpath_warning**.

---

## Architecture (Sprint 3)

```
Adapters → Inference (IMatchScorer) ← QuiptMapping.Ml (FeatureExtractor, ONNX, Hybrid)
         → MappingEngine → MappingResult
XsltGen / Validation unchanged at domain boundary.
```

- **QuiptMapping.Ml** does not add new DTOs to Domain; it implements **IMatchScorer** and shares **FeatureExtractor** feature names with the Python training pipeline.

---

## Key Files

- `src/QuiptMapping.Domain/Models/CategoryModel.cs`
- `src/QuiptMapping.Domain/Models/AttributeModel.cs`
- `src/QuiptMapping.Domain/Models/MappingCandidate.cs`
- `src/QuiptMapping.Domain/Models/MappingResult.cs`
- `src/QuiptMapping.Domain/Models/ValidationReport.cs`
- `src/QuiptMapping.Domain/Models/AttributeDataType.cs`
