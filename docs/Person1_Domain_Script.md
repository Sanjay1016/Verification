# Person 1: Domain Models & Architecture

**Role:** Domain models and overall pipeline architecture.

---

## Presentation Script (~2–3 min)

> "I'm responsible for the **domain models and overall architecture**.
>
> We use a **modular monolith**: Api, Domain, Adapters, Inference, XsltGen, Validation, and Tests. The **Domain project** holds the canonical models used by all modules.
>
> Core models:
> - **CategoryModel** – category with Id, Name, and Attributes.
> - **AttributeModel** – Key, DisplayName, DataType, Required, EnumValues, Unit.
> - **MappingCandidate** – SourceKey→TargetKey, Score 0–1, Rationale, SourceXPath, NeedsReview, and optional **Diagnostics** for explainability (Sprint 2).
> - **MappingResult** – Selected, UnmappedSource, UnmappedRequiredTarget.
> - **ValidationReport** – XsltCompiles, TransformSucceeded, Errors.
>
> Sprint 2 adds **Diagnostics** on MappingCandidate – a dictionary of score components like token_overlap, levenshtein, synonym_hit – so clients can see why a mapping was chosen."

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
- DataType and EnumValues drive compatibility checks (Sprint 2).

---

## Code Explanation: MappingCandidate

```csharp
public required string SourceKey { get; init; }
public required string TargetKey { get; init; }
public double Score { get; init; }        // 0–1, capped
public string? Rationale { get; init; }  // "token_overlap=0.83; levenshtein=0.91; type=compatible"
public string? SourceXPath { get; init; }
public bool NeedsReview { get; init; }   // true if score < threshold or enum mismatch
public IReadOnlyDictionary<string, object>? Diagnostics { get; init; }  // Sprint 2
```

- One suggested mapping per target attribute.
- **Rationale** – structured breakdown for explainability.
- **Diagnostics** – optional score components (token_overlap, levenshtein, synonym_hit, xpath_warning).

---

## Key Files

- `src/QuiptMapping.Domain/Models/CategoryModel.cs`
- `src/QuiptMapping.Domain/Models/AttributeModel.cs`
- `src/QuiptMapping.Domain/Models/MappingCandidate.cs`
- `src/QuiptMapping.Domain/Models/MappingResult.cs`
- `src/QuiptMapping.Domain/Models/ValidationReport.cs`
- `src/QuiptMapping.Domain/Models/AttributeDataType.cs`
