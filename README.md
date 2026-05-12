# Quipt Mapping – Sprint 2 & 3

End-to-end pipeline that maps Quipt catalog attributes to sales channel specs, generates XSLT 1.0, and validates the transform.

- **Sprint 2**: Semantic matching, schema-aware compatibility, explainability, configurable rules, benchmark evaluation.
- **Sprint 3**: Supervised ML (ONNX + hybrid/heuristic modes), dataset builder, Python training, evaluation artifacts, `GET /api/Ml/status`.

## Prerequisites

- **.NET 8 SDK**

  ```powershell
  dotnet --version   # should show 8.x
  ```

- **Python 3.10+** (optional, for `train` / `evaluate`): see `tools/ml/README.md`.

## Project Structure

```
Project/
├── QuiptMapping.sln
├── run.ps1                 # Local run script
├── README.md
├── config/
│   ├── synonyms.json        # Synonym groups for semantic matching
│   ├── abbreviations.json   # Abbreviation expansions
│   └── ml.json              # ML mode, thresholds, hybrid weights, paths
├── artifacts/ml/            # Generated: dataset.csv, model.onnx, metrics.json, plots (gitignored optional)
├── samples/
│   ├── gold/                # Additional gold JSON files for dataset
│   ├── quipt-spec.json      # Quipt attribute spec
│   ├── channel-spec.json    # Channel (eBay/Amazon) spec
│   ├── sample-catalog.xml   # Sample Quipt catalog XML
│   ├── gold-mapping.json    # Gold standard for benchmark + dataset
│   └── request.json         # Full API request example
├── tools/ml/                # Python train.py, requirements.txt
├── src/
│   ├── QuiptMapping.Api/         # Web API, controllers, services
│   ├── QuiptMapping.Domain/       # Canonical models
│   ├── QuiptMapping.Adapters/     # Quipt & channel spec parsers
│   ├── QuiptMapping.Inference/    # IMatchScorer, heuristics, normalization
│   ├── QuiptMapping.Ml/           # FeatureExtractor, ONNX MlScorer, HybridScorer
│   ├── QuiptMapping.DatasetTool/ # Builds artifacts/ml/dataset.csv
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

### ML config (`config/ml.json`)

```json
{
  "enabled": true,
  "mode": "hybrid",
  "modelPath": "artifacts/ml/model.onnx",
  "threshold": 0.75,
  "hybridWeightMl": 0.7,
  "hybridWeightHeuristic": 0.3,
  "negativeSamplingPerPositive": 20,
  "randomSeed": 42
}
```

- **`mode`**: `heuristic_only` | `ml_only` | `hybrid`. If `model.onnx` is missing, hybrid falls back to heuristic-only for scoring.
- **`diagnostics`**: `ml_probability`, `heuristic_score`, `hybrid_score`, `threshold` when ML is enabled.

## ML pipeline (Sprint 3)

| Step | Command | Output |
|------|---------|--------|
| Build dataset | `.\run.ps1 dataset` | `artifacts/ml/dataset.csv` |
| Train + plots | `.\run.ps1 train` | `artifacts/ml/model.onnx`, `artifacts/ml/metrics.json`, PNG plots under `artifacts/ml/` |
| Show metrics | `.\run.ps1 evaluate` | Prints `metrics.json`, checks plot files exist |
| Benchmark (accuracy vs gold) | `.\run.ps1 benchmark` or `.\run.ps1 benchmark -Mode hybrid` | Console metrics (see Benchmark Tests below) |

Or manually:

```powershell
dotnet run --project src\QuiptMapping.DatasetTool\QuiptMapping.DatasetTool.csproj -c Release
pip install -r tools\ml\requirements.txt
python tools\ml\train.py
```

**Example `evaluate` output** (after training):

```text
{ "n_rows": 800, "pos": 20, "neg": 780, ... }
OK confusion_matrix.png
OK learning_curve.png
OK roc_curve.png
OK pr_curve.png
```

Plot files are written next to the model, under **`artifacts/ml/`** (for example `artifacts/ml/confusion_matrix.png`, `artifacts/ml/learning_curve.png`, `artifacts/ml/roc_curve.png`, `artifacts/ml/pr_curve.png`). Open the PNG files in any image viewer.

**API**: `GET /api/Ml/status` — whether `model.onnx` exists and optional `metrics.json` summary.

## Benchmark Tests

The benchmark harness evaluates mapping accuracy against a gold standard (`samples/gold-mapping.json`). It can run in three **modes**: `heuristic_only`, `ml_only`, or `hybrid`.

**Mode resolution (first match wins for override intent):**

1. **`QUIPTMAPPING_MODE`** environment variable (`heuristic_only` | `ml_only` | `hybrid`) — overrides `config/ml.json` when set.
2. Otherwise **`config/ml.json`** (`enabled`, `mode`) applies.

**Commands (printed metrics use `--logger` detailed):**

```powershell
# Uses config/ml.json (and env if set)
.\run.ps1 benchmark

# Same as: second positional mode
.\run.ps1 benchmark hybrid

# Named parameter
.\run.ps1 benchmark -Mode ml_only

# PowerShell-style --mode (parsed by run.ps1)
.\run.ps1 benchmark --mode heuristic_only

# Or set env for the session, then run tests directly
$env:QUIPTMAPPING_MODE = "hybrid"
dotnet test QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingBenchmarkTests" --logger "console;verbosity=detailed"
Remove-Item Env:\QUIPTMAPPING_MODE -ErrorAction SilentlyContinue
```

**Example output (hybrid / ML modes also print ML summary when numeric scores exist):**

```text
--- Mapping Benchmark ---
Mode:              hybrid
Top-1 accuracy:    100.00% (20/20)
Required coverage:  75.00% (3/4)
Unmapped required: [Brand]
Avg ml_probability: 0.8234 (over 12 mappings with numeric ML score)
Below threshold (0.75): 8.3%
```

Heuristic-only example:

```text
--- Mapping Benchmark ---
Mode:              heuristic_only
Top-1 accuracy:    100.00% (20/20)
Required coverage:  75.00% (3/4)
Unmapped required: [Brand]
```

If `QUIPTMAPPING_MODE` is set, the **Mode** line shows the effective mode and notes the env override, for example: `hybrid (env QUIPTMAPPING_MODE)`.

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
- **Mode**: effective mapping mode after `config/ml.json` and optional `QUIPTMAPPING_MODE`
- **Top-1 accuracy**: correct gold pairs / total gold pairs
- **Required coverage**: mapped required targets / total required on channel spec
- **Unmapped required**: first few unmapped required target keys
- **ML / hybrid** (when applicable): average `ml_probability` over mappings with a numeric score, and share of those scores below the configured threshold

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

- **Modular monolith**: Api, Domain, Adapters, Inference, Ml, XsltGen, Validation, Tests
- **Mapping engine**: `IMatchScorer` — **HeuristicMatchScorer** (WeightedScorer + compatibility), **HybridMatchScorer** / **MlOnlyMatchScorer** (ONNX via `Microsoft.ML.OnnxRuntime`)
- **Features**: `FeatureExtractor` in `QuiptMapping.Ml` (same vectors for CSV training and runtime inference)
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
  - `FeatureExtractorTests`, `DatasetBuilderTests` (Sprint 3)
- **Benchmark**
  - `MappingBenchmarkTests.Benchmark_WithGoldMapping_ComputesMetrics`
- **Integration tests**
  - `PostGenerate_*`, `GetMlStatus_*`, heuristic fallback without ONNX (Sprint 3)
  - `MappingMlOnnxIntegrationTests` — runs only if `artifacts/ml/model.onnx` exists; asserts ML diagnostics on `POST /api/Mapping/generate` (skipped with a clear message if ONNX is absent)

## Git ignore

Generated artifacts may be listed in `.gitignore` (e.g. `artifacts/ml/*.csv`). Keep `config/ml.json` in source control.
