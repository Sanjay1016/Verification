using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuiptMapping.Adapters;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;
using QuiptMapping.Ml;
using Xunit;
using Xunit.Abstractions;

namespace QuiptMapping.Tests.Benchmark;

/// <summary>
/// Benchmark harness: loads gold-mapping.json, runs mapping engine, computes accuracy metrics.
/// Mode: config/ml.json + optional env QUIPTMAPPING_MODE (heuristic_only|ml_only|hybrid).
/// </summary>
public class MappingBenchmarkTests
{
    private const int UnmappedRequiredMaxShow = 5;
    private readonly ITestOutputHelper _output;

    public MappingBenchmarkTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Benchmark_WithGoldMapping_ComputesMetrics()
    {
        var baseDir = AppContext.BaseDirectory;
        var goldPath = Path.Combine(baseDir, "gold-mapping.json");
        if (!File.Exists(goldPath))
        {
            goldPath = Path.Combine(Directory.GetCurrentDirectory(), "samples", "gold-mapping.json");
        }
        Assert.True(File.Exists(goldPath), $"Gold mapping file not found. BaseDir: {baseDir}");

        var goldJson = File.ReadAllText(goldPath);
        using var goldDoc = JsonDocument.Parse(goldJson);
        var goldRoot = goldDoc.RootElement;
        var mappingsEl = goldRoot.GetProperty("mappings");
        var goldMappings = new Dictionary<string, string>();
        foreach (var prop in mappingsEl.EnumerateObject())
        {
            goldMappings[prop.Name] = prop.Value.GetString() ?? "";
        }

        var sampleDir = Path.GetDirectoryName(goldPath)!;
        var quiptPath = Path.Combine(sampleDir, "quipt-spec.json");
        var channelPath = Path.Combine(sampleDir, "channel-spec.json");
        if (!File.Exists(quiptPath))
        {
            quiptPath = Path.Combine(baseDir, "quipt-spec.json");
            channelPath = Path.Combine(baseDir, "channel-spec.json");
        }
        var quiptJson = File.ReadAllText(quiptPath);
        var channelJson = File.ReadAllText(channelPath);

        var quiptAdapter = new QuiptSpecAdapter(Microsoft.Extensions.Logging.Abstractions.NullLogger<QuiptSpecAdapter>.Instance);
        var channelAdapter = new ChannelSpecAdapter(Microsoft.Extensions.Logging.Abstractions.NullLogger<ChannelSpecAdapter>.Instance);

        var source = quiptAdapter.ParseJson(quiptJson);
        var target = channelAdapter.ParseJson(channelJson);

        var contentRoot = FindRepositoryRoot();
        var mlCfg = MlConfigLoader.LoadFromContentRoot(contentRoot);
        var engine = CreateMappingEngine(contentRoot, mlCfg);
        var result = engine.ComputeMappings(source, target, 0.72);

        var top1Correct = 0;
        var total = goldMappings.Count;
        var requiredTarget = target.Attributes.Where(a => a.Required).Select(a => a.Key).ToHashSet();
        var mappedRequired = result.Selected.Where(m => requiredTarget.Contains(m.TargetKey)).Select(m => m.TargetKey).ToHashSet();
        var coverage = requiredTarget.Count == 0 ? 1.0 : (double)mappedRequired.Count / requiredTarget.Count;

        foreach (var (targetKey, expectedSource) in goldMappings)
        {
            var selected = result.Selected.FirstOrDefault(m => m.TargetKey == targetKey);
            if (selected != null && selected.SourceKey == expectedSource)
                top1Correct++;
        }

        var top1Accuracy = total == 0 ? 1.0 : (double)top1Correct / total;
        var unmappedRequired = result.UnmappedRequiredTarget.ToList();
        var totalRequired = requiredTarget.Count;

        var modeLabel = mlCfg.Mode;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(MlConfigLoader.ModeEnvironmentVariable)))
            modeLabel = $"{mlCfg.Mode} (env {MlConfigLoader.ModeEnvironmentVariable})";

        var lines = new List<string>
        {
            "",
            "--- Mapping Benchmark ---",
            $"Mode:              {modeLabel}",
            $"Top-1 accuracy:    {top1Accuracy,6:P2} ({top1Correct}/{total})",
            $"Required coverage: {coverage,6:P2} ({mappedRequired.Count}/{totalRequired})",
        };

        if (unmappedRequired.Count > 0)
        {
            lines.Add(
                $"Unmapped required: [{string.Join(", ", unmappedRequired.Take(UnmappedRequiredMaxShow))}{(unmappedRequired.Count > UnmappedRequiredMaxShow ? ", ..." : "")}]");
        }

        if (string.Equals(mlCfg.Mode, "hybrid", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mlCfg.Mode, "ml_only", StringComparison.OrdinalIgnoreCase))
        {
            var (avgMl, belowPct, n) = ComputeMlStats(result, mlCfg.Threshold);
            if (n > 0)
            {
                lines.Add($"Avg ml_probability: {avgMl:F4} (over {n} mappings with numeric ML score)");
                lines.Add($"Below threshold ({mlCfg.Threshold:F2}): {belowPct:P1}");
            }
            else
            {
                lines.Add("ML stats: no numeric ml_probability in diagnostics (model missing or unavailable)");
            }
        }

        var report = string.Join(Environment.NewLine, lines) + Environment.NewLine;
        _output.WriteLine(report);
        Console.WriteLine(report);

        Assert.True(top1Accuracy >= 0.5, $"Top-1 accuracy {top1Accuracy:P1} should be >= 50%. Got {top1Correct}/{total}");
        Assert.True(coverage >= 0.5, $"Required coverage {coverage:P1} should be >= 50%");
    }

    private static (double Avg, double BelowPct, int Count) ComputeMlStats(MappingResult result, double threshold)
    {
        var probs = new List<double>();
        foreach (var m in result.Selected)
        {
            if (m.Diagnostics == null) continue;
            if (!m.Diagnostics.TryGetValue("ml_probability", out var v)) continue;
            if (v is double d)
                probs.Add(d);
            else if (v is float f)
                probs.Add(f);
            else if (v is JsonElement je && je.ValueKind == JsonValueKind.Number && je.TryGetDouble(out var jd))
                probs.Add(jd);
        }

        if (probs.Count == 0) return (0, 0, 0);
        var avg = probs.Average();
        var below = probs.Count(p => p < threshold) / (double)probs.Count;
        return (avg, below, probs.Count);
    }

    private static string FindRepositoryRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 14; i++)
        {
            if (File.Exists(Path.Combine(dir, "QuiptMapping.sln"))) return dir;
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        return AppContext.BaseDirectory;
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
