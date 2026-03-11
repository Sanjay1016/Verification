# Quipt Mapping – Sprint 2

End-to-end pipeline that maps Quipt catalog attributes to sales channel specs, generates XSLT 1.0, and validates the transform. Sprint 2 adds semantic matching, schema-aware compatibility, explainability, configurable rules, and benchmark evaluation.

## Prerequisites

- **.NET 8 SDK**

  Ensure `dotnet` is available:

  ```powershell
  dotnet --version   # should show 8.x
  ```

## Project Structure

```
Project/
├── QuiptMapping.sln
├── run.ps1                 # Local run script
├── README.md
├── config/
│   ├── synonyms.json        # Synonym groups for semantic matching
│   └── abbreviations.json  # Abbreviation expansions
├── samples/
│   ├── quipt-spec.json      # Quipt attribute spec
│   ├── channel-spec.json    # Channel (eBay/Amazon) spec
│   ├── sample-catalog.xml   # Sample Quipt catalog XML
│   ├── gold-mapping.json    # Gold standard for benchmark
│   └── request.json         # Full API request example
├── src/
│   ├── QuiptMapping.Api/         # Web API, controllers, services
│   ├── QuiptMapping.Domain/       # Canonical models
│   ├── QuiptMapping.Adapters/     # Quipt & channel spec parsers
│   ├── QuiptMapping.Inference/    # Normalization, scoring, compatibility
│   ├── QuiptMapping.XsltGen/      # XSLT 1.0 generator
│   └── QuiptMapping.Validation/   # XSLT compile & transform validation
└── tests/
    └── QuiptMapping.Tests/
        ├── Inference/       # Unit tests (pipeline, scorer, XPath)
        ├── Benchmark/       # Gold-mapping evaluation
        └── Integration/     # API integration tests
```

## Config Files

### Editing Synonym Configs

Synonyms improve semantic matching (e.g., "screen" ↔ "display", "color" ↔ "colour"). Edit `config/synonyms.json`:

```json
{
  "groups": [
    ["color", "colour", "finish", "hue"],
    ["screen", "display", "diagonal"],
    ["screen size", "display size", "diagonal size"],
    ["storage", "capacity", "hard drive", "ssd"]
  ]
}
```

- Each group is a list of equivalent terms.
- The first term is the canonical form.
- Supports phrase synonyms (e.g., "screen size" ↔ "display size").

### Editing Abbreviation Configs

Abbreviations are expanded before scoring. Edit `config/abbreviations.json`:

```json
{
  "abbreviations": {
    "diag": "diagonal",
    "mem": "memory",
    "qty": "quantity",
    "gb": "gigabytes"
  }
}
```

Config files are loaded at startup. Restart the API after changes.

## Benchmark Tests

The benchmark harness evaluates mapping accuracy against a gold standard.

**Command to run (shows printed metrics):**

```powershell
.\run.ps1 benchmark
```

Or directly:

```powershell
dotnet build QuiptMapping.sln -c Release
dotnet test QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingBenchmarkTests" --logger "console;verbosity=detailed"
```

**Example output:**

```
--- Mapping Benchmark ---
Top-1 accuracy:    100.00% (7/7)
Required coverage: 100.00% (4/4)
```

If there are unmapped required attributes:

```
--- Mapping Benchmark ---
Top-1 accuracy:     85.71% (6/7)
Required coverage:  75.00% (3/4)
Unmapped required: [Brand]
```

**Gold file format** (`samples/gold-mapping.json`):

```json
{
  "description": "Gold standard mappings",
  "mappings": {
    "Screen_Size": "SCRNSIZE",
    "Color": "GENERICCOLOR"
  }
}
```

Metrics computed:
- **Top-1 accuracy**: % of target attributes with exact expected source match
- **Coverage**: % of required target attributes that received a mapping

## How to Run

### Build

```powershell
.\run.ps1 build
# or
dotnet build QuiptMapping.sln -c Release
```

### Run Tests

```powershell
.\run.ps1 test
# or
dotnet build QuiptMapping.sln -c Release
dotnet test QuiptMapping.sln -c Release --no-build
```

### Start the API

```powershell
.\run.ps1 api
# or
dotnet run --project src\QuiptMapping.Api\QuiptMapping.Api.csproj
```

API will be available at **http://localhost:5000** (or the port in `launchSettings.json`).

- Swagger UI: **http://localhost:5000/swagger**

### Smoke Test

```powershell
.\run.ps1 smoke
```

This builds, runs tests, starts the API in the background, and calls `POST /api/mapping/generate` with `samples/request.json`.

## API Contract

### Endpoint

`POST /api/mapping/generate`

### Request

```json
{
  "quiptSpec": { "id": "...", "name": "...", "attributes": [ ... ] },
  "channelSpec": { "id": "...", "name": "...", "attributes": [ ... ] },
  "sampleCatalogXml": "<...>"   // optional, used for XPath resolution
}
```

You can use `quiptSpecXml` / `channelSpecXml` instead of JSON specs if you prefer XML input.

### Response

```json
{
  "mappings": {
    "selected": [
      {
        "sourceKey": "RAMSIZE",
        "targetKey": "RAM_Size",
        "score": 0.92,
        "rationale": "token_overlap=0.85; levenshtein=0.91; type=compatible; synonym_hit=yes",
        "diagnostics": { "token_overlap": 0.85, "levenshtein": 0.91 },
        "sourceXPath": "...",
        "needsReview": false
      }
    ],
    "unmappedSource": [ "..." ],
    "unmappedRequiredTarget": [ "..." ]
  },
  "xslt": "<xsl:stylesheet ...>",
  "validation": {
    "xsltCompiles": true,
    "transformSucceeded": true,
    "errors": []
  }
}
```

Each selected mapping includes a `rationale` (score component breakdown) and optional `diagnostics` for explainability.

## Architecture

- **Modular monolith**: Api, Domain, Adapters, Inference, XsltGen, Validation, Tests
- **Mapping engine**: semantic similarity (WeightedScorer) + schema compatibility (type, enum, required)
- **Normalization pipeline**: lowercasing, punctuation removal, snake/camel/kebab splitting, abbreviation expansion, basic plural stemming
- **XPath resolver**: tries multiple patterns against sample XML to resolve best XPath
- **XSLT 1.0** only, validated with `XslCompiledTransform`
- No external LLM calls; pure heuristics and rules

## Tests

- **Unit tests**
  - `NormalizationPipelineTests` – tokenization, synonyms, abbreviations, stemming
  - `SynonymDictionaryTests` – synonym loading and lookup
  - `WeightedScorerTests` – token overlap, Levenshtein, conflict penalties
  - `XPathResolverTests` – pattern fallbacks
- **Benchmark**
  - `MappingBenchmarkTests.Benchmark_WithGoldMapping_ComputesMetrics`
- **Integration tests**
  - `PostGenerate_WithValidRequest_ReturnsOk`
  - `PostGenerate_WithSampleXml_ProducesValidXsltThatTransforms`
  - `PostGenerate_WithRicherSpec_ReturnsExpectedMappingsAndRationale`
  - `PostGenerate_WithoutQuiptSpec_ReturnsBadRequest`
