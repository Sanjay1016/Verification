# Person 5: API Layer, Config, Samples & Testing

**Role:** API endpoint, service wiring, config, samples, benchmark, and tests.

---

## Presentation Script (~2–3 min)

> "I'm responsible for the **API, config, samples, and tests**.
>
> **MappingController** exposes POST /api/Mapping/generate with quiptSpec, channelSpec (or XML variants) and optional sampleCatalogXml. Response includes mappings (with rationale and diagnostics), xslt, and validation, with explicit application/json.
>
> **MappingService** orchestrates: adapters → inference → XSLT generation → validation. It passes **sampleCatalogXml** to ComputeMappings for XPath resolution (Sprint 2).
>
> **Config** in /config – synonyms.json, abbreviations.json – loaded at startup via AddInferenceServices. Clients can tune mapping without code changes.
>
> **Samples** in /samples – quipt-spec, channel-spec, sample-catalog, request.json, and **gold-mapping.json** for benchmark.
>
> **run.ps1** – build, test, api, smoke, **benchmark** (Sprint 2).
>
> **Tests**: 42 total – unit tests for normalization, synonyms, WeightedScorer, XPathResolver; benchmark with printed metrics; integration tests for API, XSLT, and richer spec with rationale/diagnostics."

---

## Code Explanation: MappingService Pipeline

```csharp
source = _quiptAdapter.ParseJson(json);   // or ParseXml(quiptSpecXml)
target = _channelAdapter.ParseJson(json); // or ParseXml(channelSpecXml)

var mappings = _mappingEngine.ComputeMappings(source, target, 0.72, sampleCatalogXml);  // Sprint 2: sampleCatalogXml
var xslt = _xsltGenerator.Generate(mappings);
var validation = _validator.Validate(xslt, sampleCatalogXml);

return (mappings, xslt, validation);
```

- Single place that wires the full pipeline.
- sampleCatalogXml used for XPath resolution and validation.

---

## Code Explanation: MappingController

```csharp
[HttpPost("generate")]
[Produces("application/json")]
[ProducesResponseType(typeof(GenerateMappingResponse), StatusCodes.Status200OK)]
public ActionResult<GenerateMappingResponse> Generate([FromBody] GenerateMappingRequest request)
{
    var (mappings, xslt, validation) = _mappingService.Generate(...);
    return Ok(new GenerateMappingResponse { Mappings = ..., Xslt = xslt, Validation = ... });
}
```

- Mappings include **Diagnostics** on each selected candidate (Sprint 2).
- `[Produces("application/json")]` ensures Swagger documents JSON.

---

## Code Explanation: Request/Response DTOs

**Request:** (unchanged)
```csharp
public JsonElement? QuiptSpec { get; set; }
public string? QuiptSpecXml { get; set; }
public JsonElement? ChannelSpec { get; set; }
public string? ChannelSpecXml { get; set; }
public string? SampleCatalogXml { get; set; }
```

**Response:** (Sprint 2 – Diagnostics)
```csharp
public MappingResultDto Mappings { get; set; }   // selected, unmappedSource, unmappedRequiredTarget
public string Xslt { get; set; }
public ValidationReportDto Validation { get; set; }

// MappingCandidateDto now includes:
public IReadOnlyDictionary<string, object>? Diagnostics { get; set; }  // token_overlap, levenshtein, ...
```

---

## Code Explanation: run.ps1

```powershell
.\run.ps1 build      # dotnet build -c Release
.\run.ps1 test       # build + dotnet test
.\run.ps1 api        # dotnet run (starts API)
.\run.ps1 smoke      # build, test, start API, curl POST with samples/request.json
.\run.ps1 benchmark  # Sprint 2: build + benchmark test with printed metrics
```

---

## Code Explanation: Benchmark Output

```
--- Mapping Benchmark ---
Top-1 accuracy:    100.00% (7/7)
Required coverage: 75.00% (3/4)
Unmapped required: [Brand]
```

- Uses gold-mapping.json and samples specs.
- CI assertions: top-1 ≥ 50%, coverage ≥ 50%.

---

## Key Files

- `src/QuiptMapping.Api/Controllers/MappingController.cs`
- `src/QuiptMapping.Api/Services/MappingService.cs`
- `src/QuiptMapping.Api/Models/GenerateMappingRequest.cs`
- `src/QuiptMapping.Api/Models/GenerateMappingResponse.cs`
- `src/QuiptMapping.Api/Program.cs` (AddInferenceServices)
- `config/synonyms.json`, `config/abbreviations.json`
- `samples/request.json`, `samples/quipt-spec.json`, `samples/channel-spec.json`, `samples/sample-catalog.xml`, `samples/gold-mapping.json`
- `run.ps1`
- `tests/QuiptMapping.Tests/` (Inference unit, Benchmark, Integration)
