#!/usr/bin/env bash
# Regenerate KPI markdown for slides and print canonical regression benchmark output.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

echo "== Multi-profile KPI table -> artifacts/benchmark_kpi_summary.md (MiniLM off inside harness; hybrid/tabular onnx from config/ml.json) =="
dotnet test tests/QuiptMapping.Tests/QuiptMapping.Tests.csproj -c Release -m:1 \
  --filter "FullyQualifiedName~Benchmark_AllCatalogProfiles_WritesMarkdownKpiArtifact" \
  --logger "console;verbosity=normal"

echo ""
echo "== Canonical gold regression (samples/gold-mapping.json) =="
dotnet test tests/QuiptMapping.Tests/QuiptMapping.Tests.csproj -c Release -m:1 \
  --filter "FullyQualifiedName~MappingBenchmarkTests.Benchmark_WithGoldMapping_ComputesMetrics" \
  --logger "console;verbosity=detailed"

echo ""
echo "Open: artifacts/benchmark_kpi_summary.md"
