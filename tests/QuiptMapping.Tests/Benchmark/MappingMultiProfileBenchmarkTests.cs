using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuiptMapping.Adapters;
using QuiptMapping.Inference;
using QuiptMapping.Ml;
using Xunit;
using Xunit.Abstractions;

namespace QuiptMapping.Tests.Benchmark;

/// <summary>
/// KPI harness for slides: evaluates Top-1 vs gold across every catalog profile in
/// <c>config/catalog_profiles.json</c>, writes <c>artifacts/benchmark_kpi_summary.md</c>.
/// MiniLM is turned off inside this harness so the sweep completes in reasonable time;
/// Hybrid still uses heuristic + tabular ONNX per <c>config/ml.json</c> and env overrides.
/// </summary>
public class MappingMultiProfileBenchmarkTests
{
    private readonly ITestOutputHelper _output;

    public MappingMultiProfileBenchmarkTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>
    /// Optional CI gate off by default — set <c>QUIPTMAPPING_KPI_GATE=1</c> to enforce pooled Top-1 &amp; coverage floors.
    /// </summary>
    private const double OptionalGateOverallTop1 = 0.45;

    private const double OptionalGateMeanCoverage = 0.60;

    /// <summary>Optional course UAT gate — set <c>QUIPTMAPPING_UAT_KPI_GATE=1</c> to enforce Test Plan Top-1 &gt; 85% (CSC234).</summary>
    private const double UatCourseKpiTop1 = 0.85;

    [Fact]
    public void Benchmark_AllCatalogProfiles_WritesMarkdownKpiArtifact()
    {
        var root = FindRepositoryRoot();
        var catalogPath = Path.Combine(root, "config", "catalog_profiles.json");
        Assert.True(File.Exists(catalogPath), $"Missing {catalogPath}");

        using var doc = JsonDocument.Parse(File.ReadAllText(catalogPath));
        var profilesEl = doc.RootElement.GetProperty("profiles");

        var mlBase = LoadMlConfigBench(root);
        var mlCfg = mlBase;
        var engine = CreateMappingEngine(root, mlCfg);

        var quiptAdapter = new QuiptSpecAdapter(Microsoft.Extensions.Logging.Abstractions.NullLogger<QuiptSpecAdapter>.Instance);
        var channelAdapter = new ChannelSpecAdapter(Microsoft.Extensions.Logging.Abstractions.NullLogger<ChannelSpecAdapter>.Instance);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# KPI benchmark — catalog profiles vs gold mappings");
        sb.AppendLine();
        sb.AppendLine($"Generated UTC: `{DateTime.UtcNow:O}`");
        sb.AppendLine();
        sb.AppendLine("## Execution notes");
        sb.AppendLine();
        sb.AppendLine("- **Hybrid mode**: uses `hybridWeightMl`, `hybridWeightHeuristic`, and ONNX tabular scorer when configured.");
        sb.AppendLine("- **MiniLM is disabled for this sweep** (`minilmEnabled: false`) so KPI generation finishes quickly; rerun the single-profile `Benchmark_WithGoldMapping_ComputesMetrics` with full config for semantic MiniLM numbers.");
        sb.AppendLine("- Mode follows **`config/ml.json`** and optional **`QUIPTMAPPING_MODE`** env override.");
        sb.AppendLine();
        sb.AppendLine("## KPI table (for slides)");
        sb.AppendLine();
        sb.AppendLine("| Profile | Channel | Display name | Gold pairs | Top-1 accuracy | Req. coverage |");
        sb.AppendLine("|---------|---------|---------------|------------|-----------------|---------------|");

        var modeLabel = mlCfg.Mode;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(MlConfigLoader.ModeEnvironmentVariable)))
            modeLabel += $" (env {MlConfigLoader.ModeEnvironmentVariable})";

        var summaryLines = new List<string>
        {
            $"MiniLM in this sweep: off (tabular + heuristic hybrid). Mode: {modeLabel}",
        };

        var totalGold = 0;
        var totalCorrect = 0;
        double covSum = 0;
        var nProfiles = 0;

        foreach (var row in profilesEl.EnumerateArray())
        {
            nProfiles++;
            var profileKey = row.GetProperty("profileKey").GetString()!;
            var display = row.TryGetProperty("displayName", out var dn)
                ? (dn.GetString() ?? profileKey)
                : profileKey;
            var channelName = row.TryGetProperty("channelName", out var ch)
                ? (ch.GetString() ?? "")
                : "";
            var goldRel = row.GetProperty("goldMappingRelativePath").GetString()!;
            var quiptRel = row.GetProperty("quiptSpecRelativePath").GetString()!;
            var chanRel = row.GetProperty("channelSpecRelativePath").GetString()!;

            var goldPath = Path.Combine(root, goldRel);
            Assert.True(File.Exists(goldPath), $"Missing gold file: {goldPath}");

            using var goldDoc = JsonDocument.Parse(File.ReadAllText(goldPath));
            var mappingsEl = goldDoc.RootElement.GetProperty("mappings");
            var goldMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in mappingsEl.EnumerateObject())
                goldMappings[prop.Name] = prop.Value.GetString() ?? "";

            var quiptJson = File.ReadAllText(Path.Combine(root, quiptRel));
            var chanJson = File.ReadAllText(Path.Combine(root, chanRel));
            var source = quiptAdapter.ParseJson(quiptJson);
            var target = channelAdapter.ParseJson(chanJson);

            var result = engine.ComputeMappings(source, target, 0.72);

            var top1Correct = 0;
            foreach (var (targetKey, expectedSource) in goldMappings)
            {
                var selected = result.Selected.FirstOrDefault(m =>
                    string.Equals(m.TargetKey, targetKey, StringComparison.OrdinalIgnoreCase));
                if (selected != null
                    && string.Equals(selected.SourceKey, expectedSource, StringComparison.OrdinalIgnoreCase))
                    top1Correct++;
            }

            var total = goldMappings.Count;
            var top1 = total == 0 ? 1.0 : (double)top1Correct / total;

            var requiredKeys = target.Attributes.Where(a => a.Required).Select(a => a.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var mappedRequired = result.Selected
                .Where(m => requiredKeys.Contains(m.TargetKey))
                .Select(m => m.TargetKey)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var cov = requiredKeys.Count == 0 ? 1.0 : mappedRequired.Count / (double)requiredKeys.Count;

            totalGold += total;
            totalCorrect += top1Correct;
            covSum += cov;

            summaryLines.Add(
                $"{profileKey}: Top-1 {top1:P1} ({top1Correct}/{total}), coverage {cov:P1}");

            sb.Append("| ");
            sb.Append(profileKey.Replace("|", "\\|"));
            sb.Append(" | ");
            sb.Append(channelName.Replace("|", "\\|"));
            sb.Append(" | ");
            sb.Append(display.Replace("|", "\\|").Replace('\n', ' '));
            sb.Append(" | ");
            sb.Append(total.ToString(CultureInfo.InvariantCulture));
            sb.Append(" | ");
            sb.Append($"{100.0 * top1:F1}%");
            sb.Append(" | ");
            sb.Append($"{100.0 * cov:F1}%");
            sb.AppendLine(" |");
        }

        var microOverall = totalGold == 0 ? 1.0 : totalCorrect / (double)totalGold;
        var meanCov = nProfiles > 0 ? covSum / nProfiles : 0;

        sb.AppendLine();
        sb.AppendLine("## Roll-up lines (paste into slides)");
        sb.AppendLine();
        sb.AppendLine($"- **Profiles evaluated:** {nProfiles}");
        sb.AppendLine($"- **Gold pairs (total):** {totalGold}");
        sb.AppendLine(FormattableString.Invariant(
                $"- **Micro-averaged Top-1 (pool all gold pairs):** {microOverall:P1} ({totalCorrect}/{totalGold})"));
        sb.AppendLine(FormattableString.Invariant(
                $"- **Mean required coverage across profiles:** {meanCov:P1}"));
        sb.AppendLine();

        sb.AppendLine("Single canonical benchmark (`samples/gold-mapping.json`): run `MappingBenchmarkTests` for tighter regression.");
        sb.AppendLine();

        var reportPath = Path.Combine(root, "artifacts", "benchmark_kpi_summary.md");
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        File.WriteAllText(reportPath, sb.ToString());

        foreach (var line in summaryLines)
        {
            _output.WriteLine(line);
            Console.WriteLine(line);
        }

        var consoleBlock = "### Console summary\n```\n" + string.Join("\n", summaryLines) + "\n```\n";
        File.AppendAllText(reportPath, consoleBlock);

        var msg = $"Wrote {reportPath}";
        _output.WriteLine(msg);
        Console.WriteLine(msg);

        Assert.True(totalGold > 0, "Expected at least one gold pair across profiles.");

        if (IsKpiGateEnabled())
        {
            Assert.True(microOverall >= OptionalGateOverallTop1,
                $"Micro Top-1 {microOverall:P1} is below gate {OptionalGateOverallTop1:P0}. Improve model/gold alignment or unset QUIPTMAPPING_KPI_GATE.");
            Assert.True(meanCov >= OptionalGateMeanCoverage,
                $"Mean coverage {meanCov:P1} is below gate {OptionalGateMeanCoverage:P0}.");
        }

        if (IsUatKpiGateEnabled())
        {
            Assert.True(microOverall >= UatCourseKpiTop1,
                $"Micro Top-1 {microOverall:P1} is below CSC234 UAT KPI {UatCourseKpiTop1:P0}. Improve mappings/gold or unset QUIPTMAPPING_UAT_KPI_GATE.");
        }
    }

    private static bool IsKpiGateEnabled()
    {
        var v = Environment.GetEnvironmentVariable("QUIPTMAPPING_KPI_GATE")?.Trim();
        return string.Equals(v, "1", StringComparison.OrdinalIgnoreCase)
               || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUatKpiGateEnabled()
    {
        var v = Environment.GetEnvironmentVariable("QUIPTMAPPING_UAT_KPI_GATE")?.Trim();
        return string.Equals(v, "1", StringComparison.OrdinalIgnoreCase)
               || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Loads ml.json, applies env mode override, and disables MiniLM for bench speed.</summary>
    private static MlConfig LoadMlConfigBench(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "config", "ml.json");
        Assert.True(File.Exists(path), $"Missing {path}");
        var json = File.ReadAllText(path);
        var baseCfg = JsonSerializer.Deserialize<MlConfig>(
                          json,
                          new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                      ?? throw new InvalidOperationException("Invalid ml.json");
        var bench = CloneWithMinilmDisabled(baseCfg);
        // OS env <c>QUIPTMAPPING_MODE</c> overrides <c>ml.json.mode</c> when set (same rule as benchmarks).
        return MlConfigLoader.ApplyEnvironmentOverride(bench, configurationModeFallback: null);
    }

    private static MlConfig CloneWithMinilmDisabled(MlConfig c)
    {
        return new MlConfig
        {
            Enabled = c.Enabled,
            Mode = c.Mode,
            ModelPath = c.ModelPath,
            Threshold = c.Threshold,
            HybridWeightMl = c.HybridWeightMl,
            HybridWeightHeuristic = c.HybridWeightHeuristic,
            MaxCandidatesPerTarget = c.MaxCandidatesPerTarget,
            NegativeSamplingPerPositive = c.NegativeSamplingPerPositive,
            RandomSeed = c.RandomSeed,
            HardNegativeTopK = c.HardNegativeTopK,
            MinilmEnabled = false,
            MinilmModelPath = c.MinilmModelPath,
            MinilmVocabPath = c.MinilmVocabPath,
            MinilmMaxLength = c.MinilmMaxLength,
            MinilmHybridWeight = c.MinilmHybridWeight,
        };
    }

    private static string FindRepositoryRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 16; i++)
        {
            if (File.Exists(Path.Combine(dir, "QuiptMapping.sln"))) return dir;
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        return Directory.GetCurrentDirectory();
    }

    private static IMappingEngine CreateMappingEngine(string contentRoot, MlConfig mlCfg)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInferenceServices();
        services.AddQuiptMappingMl(mlCfg, contentRoot);
        var sp = services.BuildServiceProvider();
        return sp.GetRequiredService<IMappingEngine>();
    }
}
