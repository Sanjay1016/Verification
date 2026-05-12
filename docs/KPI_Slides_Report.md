# KPI evidence for slides

## What runs

Two complementary checks:

### 1) Multi-catalog KPI table (Markdown for slides)

- **Test:** `MappingMultiProfileBenchmarkTests.Benchmark_AllCatalogProfiles_WritesMarkdownKpiArtifact`
- **Writes:** [`artifacts/benchmark_kpi_summary.md`](../artifacts/benchmark_kpi_summary.md)
- **Gold:** one file per marketplace slice under `samples/gold/by-profile/` (keys match `config/catalog_profiles.json`)

**Important:** For speed, this harness **loads `config/ml.json` but forces `minilmEnabled: false`**. You still run **Hybrid** scoring with **tabular ONNX + heuristics** when `mode` is `hybrid`.

### 2) Canonical regression benchmark (single gold set)

- **Test:** `MappingBenchmarkTests.Benchmark_WithGoldMapping_ComputesMetrics`
- **Gold:** `samples/gold-mapping.json` plus `samples/quipt-spec.json` / `samples/channel-spec.json`
- Uses your full ML config (**including MiniLM**) from `config/ml.json` unless `QUIPTMAPPING_MODE` overrides it.

## Commands (macOS / Linux)

From repo root:

```bash
chmod +x scripts/report_benchmark_kpis.sh
./scripts/report_benchmark_kpis.sh
```

Or run tests directly:

```bash
dotnet test tests/QuiptMapping.Tests/QuiptMapping.Tests.csproj -c Release -m:1 \
  --filter "FullyQualifiedName~Benchmark_AllCatalogProfiles_WritesMarkdownKpiArtifact" \
  --logger "console;verbosity=normal"

dotnet test tests/QuiptMapping.Tests/QuiptMapping.Tests.csproj -c Release -m:1 \
  --filter "FullyQualifiedName~MappingBenchmarkTests.Benchmark_WithGoldMapping_ComputesMetrics" \
  --logger "console;verbosity=detailed"
```

## Windows (PowerShell)

```powershell
.\scripts\report_benchmark_kpis.ps1
```

(Create the `.ps1` by mirroring the shell script if you need it.)

## Optional strict KPI gate on the multi-profile table

By default the multi-profile test **always passes** as long as gold files exist; it is primarily a **measurement/report** tool.

Set this to additionally enforce pooled Top‑1 ≥ 45% and mean coverage ≥ 60%:

```bash
export QUIPTMAPPING_KPI_GATE=1
```

## What to paste on slides

From `artifacts/benchmark_kpi_summary.md`:

- The **Markdown table** (per profile Top‑1 vs gold)
- The **Roll-up** bullets at the bottom (micro Top‑1, mean required coverage)

Mention verbally that MiniLM was disabled **only for the multi-profile sweep** to keep CSV-style KPI generation fast.
