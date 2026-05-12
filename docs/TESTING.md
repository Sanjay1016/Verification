# Testing overview — Quipt XSLT Automation Engine

This document maps **automated tests and checks** in the repo to the **CSC234 Team Delta Test Plan** themes (API, inference, XSLT, accuracy, channels, access control). It is not a replacement for Excel test cases or manual UAT.

## Automated test layers (xUnit)

| Area | Location | What it covers |
|------|----------|----------------|
| **Inference — normalization** | `tests/.../Inference/NormalizationPipelineTests.cs` | Tokenization, synonyms, abbreviations, stemming |
| **Inference — strings** | `StringNormalizerTests.cs` | Legacy normalizer helpers |
| **Inference — synonyms** | `SynonymDictionaryTests.cs` | JSON synonym loading and lookup |
| **Inference — XPath** | `XPathResolverTests.cs` | Quipt catalog XPath patterns |
| **Inference — scoring** | `WeightedScorerTests.cs`, `SimilarityScorerTests.cs` | Token overlap, Levenshtein, penalties |
| **Inference — warnings** | `MappingWarningBuilderTests.cs` | Category sniff / mismatch hints |
| **ML** | `FeatureExtractorTests.cs`, `DatasetBuilderTests.cs`, `MiniLmPairTextBuilderTests.cs` | Feature vector alignment, dataset rows, MiniLM text templates |
| **API — JSON** | `Api/GenerateMappingRequestJsonConverterTests.cs` | Shorthand request envelope |
| **API — HTTP** | `Integration/MappingApiTests.cs` | `POST /api/mapping/generate`, sample XML, hybrid/ML paths where applicable |
| **API — ML status** | `Integration/MlApiTests.cs` | `GET /api/ml/status` |
| **API — health** | `Integration/MappingApiTests.cs` | `GET /health` |
| **API — security** | `Security/ApiKeyMiddlewareTests.cs` | Optional API key on `/api/*` when `config/api_security.json` enables it |
| **Validation** | `Validation/XsltValidatorStructureTests.cs` | XSLT 1.0 root element check + compile |
| **Integration — scenarios** | `SmartphoneMappingScenarioTests.cs`, `TemplateFirstInferenceIntegrationTests.cs` | End-to-end API flows |
| **Integration — ONNX** | `MappingMlOnnxIntegrationTests.cs` | ML diagnostics when `artifacts/ml/model.onnx` exists (skipped otherwise) |
| **Benchmark — single gold** | `Benchmark/MappingBenchmarkTests.cs` | Top-1 vs `samples/gold-mapping.json`, required coverage, ML stats |
| **Benchmark — all profiles** | `Benchmark/MappingMultiProfileBenchmarkTests.cs` | Every row in `config/catalog_profiles.json` vs per-profile gold; writes `artifacts/benchmark_kpi_summary.md` |

## KPI and gates (test plan alignment)

- **Micro-averaged Top-1** and **required-channel coverage** are computed in benchmark tests against **gold JSON** under `samples/gold/` and `samples/gold/by-profile/`.
- **Optional CI gate (lower floor):** set `QUIPTMAPPING_KPI_GATE=1` — enforces pooled Top-1 ≥ 45% and mean required coverage ≥ 60% (engineering regression guard; see test constants).
- **Course UAT-style gate (>85% Top-1):** set `QUIPTMAPPING_UAT_KPI_GATE=1` — enforces micro Top-1 ≥ **85%** on the multi-profile benchmark (matches CSC234 test plan wording; **off by default** so local/CI runs do not fail until gold + engine meet that bar).

Run benchmarks (after build):

```powershell
dotnet test QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingBenchmarkTests" --logger "console;verbosity=detailed"
dotnet test QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingMultiProfileBenchmarkTests"
```

## XSLT validation (plan vs implementation)

| Test plan item | In repo |
|----------------|---------|
| Valid XSLT 1.0 | `XsltValidator` uses `XslCompiledTransform.Load` + optional transform on sample XML |
| “XSD schema validation of generated XSLT” | **Partial:** structural check that the document root is `xsl:stylesheet` in the XSLT 1.0 namespace; **no** bundled W3C XSLT XSD file. Full XSD validation would require shipping schema files and an XSD validator step. |

## Channels (Amazon + “Best Buy”)

- **Amazon and eBay** are covered by existing catalog specs and profiles.
- **Best Buy (demo):** `samples/catalog/channel-bestbuy-smartphones.json`, profile `smartphones_bestbuy` in `config/catalog_profiles.json`, gold `samples/gold/by-profile/smartphones_bestbuy.json`. Use `catalogProfileKey: "smartphones_bestbuy"` or `marketplaceHint` matching Best Buy for template inference (see `CatalogProfileRegistry`).

## API access control

- `config/api_security.json`: when `requireApiKey` is `true` and `validKeys` is non-empty, requests to **`/api/*`** must send the configured header (default `X-Api-Key`). Static files, `/health`, and `/swagger` are **not** gated so local UI/Swagger still work unless you add separate rules.

## CI

- GitHub Actions (`.github/workflows/ci.yml`): `dotnet restore`, `dotnet build`, `dotnet test` on Ubuntu / .NET 8.

## What is still manual / out of code

Per the original test plan PDF: **Excel test case registers**, **Quipt SME sign-off**, **formal UAT sessions**, **load/performance testing beyond response time spot-checks**, and **live production Quipt/marketplace integration** are process and environment items, not fully encoded in this repository.
