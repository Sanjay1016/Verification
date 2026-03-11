# Sprint 1 – Team Presentation Scripts

**Project:** Quipt Mapping Pipeline  
**Sprint Goal:** End-to-end pipeline: Specs → Mappings → XSLT → Validation  
**Team:** 5 members  

---

## Person 1: Domain Models & Architecture

### Presentation Script (2–3 min)

> "I'm responsible for the **domain models and overall architecture**.
>
> The pipeline uses a **modular monolith**: Api, Domain, Adapters, Inference, XsltGen, Validation, and Tests. The **Domain project** holds the shared models that all other modules use.
>
> Our core models:
> - **CategoryModel** – a product category with an ID, name, and list of attributes.
> - **AttributeModel** – one attribute with Key, DisplayName, DataType (string/number/bool/date), Required, EnumValues, and Unit.
> - **MappingCandidate** – a suggested mapping from source to target: SourceKey, TargetKey, Score 0–1, Rationale, SourceXPath, NeedsReview.
> - **MappingResult** – the full result: Selected mappings, UnmappedSource, UnmappedRequiredTarget.
> - **ValidationReport** – whether XSLT compiles and whether the transform succeeded, plus any errors.
>
> These models are the **single source of truth** for the pipeline. Adapters produce them, Inference consumes them, and the API exposes them via DTOs."

### Code Highlights

**CategoryModel** (`src/QuiptMapping.Domain/Models/CategoryModel.cs`)

```csharp
public class CategoryModel
{
    public required string Id { get; init; }
    public string? Name { get; init; }
    public required IReadOnlyList<AttributeModel> Attributes { get; init; }
}
```

- `required` makes the compiler enforce that these fields are set.
- `init` keeps objects immutable after creation.

**AttributeModel** (`src/QuiptMapping.Domain/Models/AttributeModel.cs`)

```csharp
public required string Key { get; init; }        // e.g. "RAMSIZE", "screen_size"
public string? DisplayName { get; init; }         // e.g. "RAM Size"
public AttributeDataType DataType { get; init; }   // String, Number, Bool, Date
public bool Required { get; init; }
```

- Key is used for matching and XPath building.
- DataType is used for type compatibility scoring.

**MappingCandidate** (`src/QuiptMapping.Domain/Models/MappingCandidate.cs`)

```csharp
public required string SourceKey { get; init; }   // From Quipt (e.g. RAMSIZE)
public required string TargetKey { get; init; }   // From channel (e.g. RAM_Size)
public double Score { get; init; }                // 0–1, capped for reporting
public string? Rationale { get; init; }           // "exact match", "token overlap"
public string? SourceXPath { get; init; }        // XPath to extract value from catalog XML
public bool NeedsReview { get; init; }            // True if score < 0.72
```

---

## Person 2: Spec Adapters

### Presentation Script (2–3 min)

> "I'm responsible for the **spec adapters** – parsing Quipt and channel specs from JSON or XML into our canonical **CategoryModel**.
>
> We have two adapters: **QuiptSpecAdapter** and **ChannelSpecAdapter**, both implementing **ISpecAdapter**. They detect the schema and use the right parser:
>
> - **JSON**: supports generic `{ id, name, attributes }` and Quipt-specific structures.
> - **XML**: supports Quipt catalog style `Catalog/Attributes/Attribute` with Code and Value, and generic Attribute lists.
>
> If the schema is unknown, we **infer** structure from patterns like attribute arrays. This makes the pipeline tolerant of different input shapes."

### Code Highlights

**Adapter interface** (`src/QuiptMapping.Adapters/ISpecAdapter.cs`)

```csharp
public interface ISpecAdapter
{
    CategoryModel ParseJson(string json);
    CategoryModel ParseXml(string xml);
}
```

**QuiptSpecAdapter – JSON flow** (`src/QuiptMapping.Adapters/QuiptSpecAdapter.cs`)

```csharp
public CategoryModel ParseJson(string json)
{
    using var doc = JsonDocument.Parse(json);
    var root = doc.RootElement;

    if (root.TryGetProperty("categoryId", out _))
        return ParseQuiptTaxonomyJson(root);
    if (root.TryGetProperty("attributes", out _))
        return ParseGenericSpecJson(root);

    return InferFromJson(root);  // Fallback for unknown schema
}
```

- Uses `TryGetProperty` to decide which parser to use.
- `ParseGenericSpecJson` reads `id`, `name`, and an `attributes` array of `{ key, displayName, dataType, required }`.

**Quipt catalog XML** – matches `Catalog/Attributes/Attribute`:

```csharp
var attributes = root.Descendants()
    .Where(e => e.Name.LocalName == "Attribute")
    .ToList();
```

- Uses `local-name()` so it works with namespaces (e.g. Quipt `xmlns`).

---

## Person 3: Inference Engine

### Presentation Script (2–3 min)

> "I'm responsible for the **inference engine** – rule-based and string-similarity mapping from Quipt attributes to channel attributes.
>
> The engine has four main components:
>
> 1. **StringNormalizer** – tokenizes, normalizes, and expands synonyms (e.g. RAMSIZE→RAM SIZE, colour→color). Uses **CompoundSplits** for things like RAMSIZE and GENERICCOLOR.
>
> 2. **SimilarityScorer** – combines **token overlap** (Jaccard-like) and **Levenshtein distance** with weights 0.6 and 0.4.
>
> 3. **TypeCompatibility** – applies a multiplier: 1.1 for identical types, 0.7–0.95 for mismatches.
>
> 4. **MappingEngine** – for each target attribute, finds the best source match. Returns the top candidate if score > 0.72, otherwise marks as 'needs review'. Scores are capped at 1.0 for reporting."

### Code Highlights

**StringNormalizer – CompoundSplits** (`src/QuiptMapping.Inference/StringNormalizer.cs`)

```csharp
["RAMSIZE"] = "RAM SIZE",
["GENERICCOLOR"] = "COLOR",
["HDSIZE"] = "HARD DRIVE SIZE",
```

- Splits compound keys so "RAMSIZE" and "RAM_Size" produce overlapping tokens.

**SimilarityScorer – combined score** (`src/QuiptMapping.Inference/SimilarityScorer.cs`)

```csharp
var tokenOverlap = ComputeTokenOverlap(tokens1, tokens2);  // Jaccard: |intersection|/|union|
var levenshteinSim = 1.0 - (LevenshteinDistance(norm1, norm2) / Math.Max(len1, len2));

return 0.6 * tokenOverlap + 0.4 * Math.Max(0, levenshteinSim);
```

**MappingEngine – FindBestMatch** (`src/QuiptMapping.Inference/MappingEngine.cs`)

```csharp
var rawScore = SimilarityScorer.ComputeSimilarity(sourceAttr.Key, targetAttr.Key);
var typeMult = TypeCompatibility.GetCompatibilityMultiplier(sourceAttr.DataType, targetAttr.DataType);
var score = rawScore * typeMult;

// Use display name as backup
score = Math.Max(score, displayScore * typeMult * 0.9);

var cappedScore = Math.Min(score, 1.0);  // Cap for reporting
```

- One best mapping per target attribute; threshold 0.72.

---

## Person 4: XSLT Generator & Validation

### Presentation Script (2–3 min)

> "I'm responsible for **XSLT generation and validation**.
>
> The **XsltGenerator** produces XSLT 1.0 that:
> - Wraps output in `<ChannelListings>` and `<ChannelListing>`.
> - Matches Quipt `InventoryVirtualResult` elements.
> - For each mapping, emits an element named by the target key, with value from an XPath like `.//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='RAMSIZE']/*[local-name()='Value']/*[local-name()='string']`.
>
> We avoid escaping single quotes in XPath because that would corrupt string literals.
>
> The **XsltValidator** uses .NET `XslCompiledTransform` to:
> 1. Load and compile the XSLT.
> 2. Run it against sample catalog XML if provided.
> 3. Return a ValidationReport with XsltCompiles, TransformSucceeded, and any errors."

### Code Highlights

**XsltGenerator – structure** (`src/QuiptMapping.XsltGen/XsltGenerator.cs`)

```csharp
// Root: wrap in ChannelListings, apply-templates to InventoryVirtualResult
sb.AppendLine("<xsl:template match=\"/\">");
sb.AppendLine("  <ChannelListings>");
sb.AppendLine("    <xsl:apply-templates select=\"//*[local-name()='InventoryVirtualResult']\"/>");

// Item template: one ChannelListing per item
foreach (var mapping in mappingResult.Selected.Where(m => !m.NeedsReview || m.Score >= 0.5))
{
    sb.AppendLine($"  <{targetKey}>");
    sb.AppendLine($"    <xsl:value-of select=\"{xpath}\"/>");  // XPath for source value
    sb.AppendLine($"  </{targetKey}>");
}
```

**EscapeForXmlAttribute** – safe for XPath:

```csharp
return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
// Do NOT replace ' – it breaks XPath literals like 'InventoryVirtualResult'
```

**XsltValidator** (`src/QuiptMapping.Validation/XsltValidator.cs`)

```csharp
var transform = new XslCompiledTransform();
transform.Load(xsltReader);
xsltCompiles = true;

if (!string.IsNullOrWhiteSpace(sampleXml))
{
    transform.Transform(inputReader, null, outputWriter);
    transformSucceeded = true;
}
```

---

## Person 5: API Layer, Samples & Testing

### Presentation Script (2–3 min)

> "I'm responsible for the **API layer, samples, and tests**.
>
> The **MappingController** exposes `POST /api/Mapping/generate` with:
> - Request: quiptSpec/channelSpec (JSON) or quiptSpecXml/channelSpecXml, plus optional sampleCatalogXml.
> - Response: mappings, xslt, and validation (with `[Produces("application/json")]`).
>
> The **MappingService** wires everything together: adapters → inference → XSLT generation → validation. It supports both `JsonElement` and plain objects for specs.
>
> We have **sample fixtures** in `/samples` – quipt-spec.json, channel-spec.json, sample-catalog.xml, and request.json – and a **run.ps1** script for build, test, api, and smoke.
>
> **Tests**: 22 total – unit tests for normalization and similarity, integration tests against the real API to ensure XSLT compiles and transforms."

### Code Highlights

**MappingService – pipeline flow** (`src/QuiptMapping.Api/Services/MappingService.cs`)

```csharp
source = _quiptAdapter.ParseJson(json);           // or ParseXml
target = _channelAdapter.ParseJson(json);         // or ParseXml

var mappings = _mappingEngine.ComputeMappings(source, target, scoreThreshold);
var xslt = _xsltGenerator.Generate(mappings);
var validation = _validator.Validate(xslt, sampleCatalogXml);

return (mappings, xslt, validation);
```

**MappingController** (`src/QuiptMapping.Api/Controllers/MappingController.cs`)

```csharp
[HttpPost("generate")]
[Produces("application/json")]
[ProducesResponseType(typeof(GenerateMappingResponse), StatusCodes.Status200OK)]
public ActionResult<GenerateMappingResponse> Generate([FromBody] GenerateMappingRequest request)
```

- `ActionResult<GenerateMappingResponse>` ensures Swagger documents the JSON response.

**Sample request** (`samples/request.json`)

```json
{
  "quiptSpec": { "id": "desktop-pcs", "attributes": [...] },
  "channelSpec": { "id": "111418", "attributes": [...] },
  "sampleCatalogXml": "<ArrayOfInventoryVirtualResult>...</ArrayOfInventoryVirtualResult>"
}
```

**Test categories**

- `StringNormalizerTests`, `SimilarityScorerTests` – unit tests.
- `MappingApiTests.PostGenerate_WithValidRequest_ReturnsOk` – basic API.
- `MappingApiTests.PostGenerate_WithSampleXml_ProducesValidXsltThatTransforms` – XSLT compile and transform.

---

## Pipeline Flow Summary (for anyone)

```
Request (JSON/XML specs + optional sample XML)
    ↓
QuiptSpecAdapter / ChannelSpecAdapter  →  CategoryModel (source, target)
    ↓
MappingEngine (SimilarityScorer, TypeCompatibility)  →  MappingResult
    ↓
XsltGenerator  →  XSLT 1.0 string
    ↓
XsltValidator  →  ValidationReport
    ↓
Response: { mappings, xslt, validation }
```

---

## Quick Reference: Key Files

| Person | Project | Key Files |
|--------|---------|-----------|
| 1 | Domain | `CategoryModel.cs`, `AttributeModel.cs`, `MappingCandidate.cs`, `MappingResult.cs`, `ValidationReport.cs` |
| 2 | Adapters | `QuiptSpecAdapter.cs`, `ChannelSpecAdapter.cs`, `ISpecAdapter.cs` |
| 3 | Inference | `StringNormalizer.cs`, `SimilarityScorer.cs`, `TypeCompatibility.cs`, `MappingEngine.cs` |
| 4 | XsltGen, Validation | `XsltGenerator.cs`, `XsltGeneratorOptions.cs`, `XsltValidator.cs` |
| 5 | Api | `MappingController.cs`, `MappingService.cs`, `GenerateMappingRequest.cs`, `GenerateMappingResponse.cs` |
