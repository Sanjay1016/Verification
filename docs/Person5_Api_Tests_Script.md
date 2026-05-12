# Person 5: API Layer, Config, ML Pipeline, Samples & Testing

**Role:** API endpoints, service wiring, **Sprint 3 ML config**, `run.ps1`, samples, benchmarks, and tests.

---

## Presentation Script (~3–4 min)

> "I'm responsible for the **API, configuration, samples, automation, and tests**.
>
> **MappingController** exposes **POST /api/Mapping/generate** with quiptSpec, channelSpec (or XML variants) and optional **sampleCatalogXml**. Response: mappings (rationale + **diagnostics**), **xslt**, **validation**.
>
> **GET /api/Ml/status** (Sprint 3) reports whether **`model.onnx`** exists and basic ML health for operators.
>
> **Program.cs** registers **AddInferenceServices()** and **AddQuiptMappingMl(mlConfig, contentRoot)** so **IMatchScorer** is **Heuristic / ML-only / Hybrid** per **`config/ml.json`**. **MlConfigLoader** applies optional **`QUIPTMAPPING_MODE`** env override for benchmarks/CLI.
>
> **MappingService** orchestrates: adapters → **ComputeMappings** (threshold default **0.72** in method signature—see note below vs **ml.json** threshold in diagnostics) → XSLT → validation.
>
> **Config:** `config/synonyms.json`, `config/abbreviations.json`, and **`config/ml.json`** (enabled, mode, model path, **threshold**, **hybridWeightMl** / **hybridWeightHeuristic**, dataset sampling settings).
>
> **Sprint 3 pipeline:** **DatasetTool** → **`artifacts/ml/dataset.csv`** → **Python `tools/ml/train.py`** → **`model.onnx`**, **metrics.json**, plots. **`run.ps1`** supports **dataset**, **train**, **evaluate**, **benchmark** (with **`-Mode`** heuristic_only | ml_only | hybrid), plus **build**, **test**, **api**, **smoke**.
>
> **Tests:** unit tests (inference, ML features, dataset), **MappingBenchmarkTests** (gold accuracy, mode-aware), **integration** (API + **optional ONNX test** when `artifacts/ml/model.onnx` exists). See **README** and **docs/Sprint3_Overview.md** for commands."

---

## Code Explanation: MappingService Pipeline

```csharp
source = _quiptAdapter.ParseJson(json);
target = _channelAdapter.ParseJson(json);

// Second parameter: score threshold for NeedsReview (default 0.72 if not passed from controller)
var mappings = _mappingEngine.ComputeMappings(source, target, scoreThreshold, sampleCatalogXml);
var xslt = _xsltGenerator.Generate(mappings);
var validation = _validator.Validate(xslt, sampleCatalogXml);
```

- **Note:** Controller does not pass `scoreThreshold` today, so the engine uses **0.72**. **`diagnostics.threshold`** in hybrid responses reflects **`ml.json`** (e.g. **0.75**) for product context—they are not always the same number until wired intentionally.

---

## Code Explanation: MappingController

```csharp
[HttpPost("generate")]
[Route("api/[controller]")]  // /api/Mapping/generate
[Produces("application/json")]
public ActionResult<GenerateMappingResponse> Generate([FromBody] GenerateMappingRequest request)
```

- **MlController**: `GET /api/Ml/status` for model path / loaded state.

---

## Code Explanation: Request/Response DTOs

**Request:**

```text
QuiptSpec | QuiptSpecXml, ChannelSpec | ChannelSpecXml, SampleCatalogXml (optional)
```

**Response:**

```text
Mappings (selected with Diagnostics), Xslt, Validation
```

- **Diagnostics** (Sprint 2 + 3): token_overlap, levenshtein, …; when hybrid: **ml_probability**, **heuristic_score**, **hybrid_score**, **threshold**, optional **xpath_warning**.

---

## Code Explanation: run.ps1 (current)

| Action | Purpose |
|--------|---------|
| `build` | Release build |
| `test` | build + `dotnet test` |
| `api` | build + `dotnet run` API (**Release**, `--no-build` to match build) |
| `smoke` | build + test + background API + POST sample |
| `benchmark` | build + benchmark tests; optional **`-Mode`** or **`$env:QUIPTMAPPING_MODE`** |
| `dataset` | build + DatasetTool → `artifacts/ml/dataset.csv` |
| `train` | build + dataset + Python **train.py** (model compare, ONNX, plots) |
| `evaluate` | print **metrics.json**, check plot files under **artifacts/ml/** |

---

## Code Explanation: Benchmark (Sprint 3)

- Loads **`MlConfigLoader`** + **`AddQuiptMappingMl`** so benchmark respects **config/ml.json** and env **QUIPTMAPPING_MODE**.
- Prints **mode**, top-1 accuracy, required coverage, unmapped required; optional ML stats when hybrid/ml.

---

## Code Explanation: Integration tests

- **MappingApiTests** – generate endpoint, validation, diagnostics (heuristic path).
- **MlApiTests** – **GET /api/Ml/status**, heuristic fallback without ONNX.
- **MappingMlOnnxIntegrationTests** – **skipped** if `artifacts/ml/model.onnx` missing; when present, asserts **ml_probability** / **hybrid** diagnostics on POST generate.

---

## Key Files

- `src/QuiptMapping.Api/Controllers/MappingController.cs`
- `src/QuiptMapping.Api/Controllers/MlController.cs`
- `src/QuiptMapping.Api/Services/MappingService.cs`
- `src/QuiptMapping.Api/Program.cs`
- `src/QuiptMapping.Api/Models/GenerateMappingRequest.cs`, `GenerateMappingResponse.cs`
- `config/synonyms.json`, `config/abbreviations.json`, **`config/ml.json`**
- `tools/ml/train.py`, `tools/ml/requirements.txt`
- `run.ps1`
- `samples/*`, `artifacts/ml/*` (generated)
- `tests/QuiptMapping.Tests/` (Inference, Benchmark, Integration)
- `docs/Sprint3_Overview.md`, `docs/Demo_Talking_Points.md`
