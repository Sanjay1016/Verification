$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

Write-Host "== Multi-profile KPI -> artifacts/benchmark_kpi_summary.md (MiniLM off in harness; hybrid/tabular from config/ml.json) =="
dotnet test tests/QuiptMapping.Tests/QuiptMapping.Tests.csproj -c Release -m:1 `
    --filter "FullyQualifiedName~Benchmark_AllCatalogProfiles_WritesMarkdownKpiArtifact" `
    --logger "console;verbosity=normal"

Write-Host ""
Write-Host "== Canonical gold regression (samples/gold-mapping.json) =="
dotnet test tests/QuiptMapping.Tests/QuiptMapping.Tests.csproj -c Release -m:1 `
    --filter "FullyQualifiedName~MappingBenchmarkTests.Benchmark_WithGoldMapping_ComputesMetrics" `
    --logger "console;verbosity=detailed"

Write-Host ""
Write-Host "Open artifacts/benchmark_kpi_summary.md"
