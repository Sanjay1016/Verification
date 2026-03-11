using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuiptMapping.Adapters;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;
using Xunit;
using Xunit.Abstractions;

namespace QuiptMapping.Tests.Benchmark;

/// <summary>
/// Benchmark harness: loads gold-mapping.json, runs mapping engine, computes accuracy metrics.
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

        var engine = CreateMappingEngine();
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

        var lines = new[]
        {
            "",
            "--- Mapping Benchmark ---",
            $"Top-1 accuracy:    {top1Accuracy,6:P2} ({top1Correct}/{total})",
            $"Required coverage: {coverage,6:P2} ({mappedRequired.Count}/{totalRequired})",
            unmappedRequired.Count > 0
                ? $"Unmapped required: [{string.Join(", ", unmappedRequired.Take(UnmappedRequiredMaxShow))}{(unmappedRequired.Count > UnmappedRequiredMaxShow ? ", ..." : "")}]"
                : null
        }.Where(l => l != null);

        var report = string.Join(Environment.NewLine, lines) + Environment.NewLine;
        _output.WriteLine(report);
        Console.WriteLine(report);

        Assert.True(top1Accuracy >= 0.5, $"Top-1 accuracy {top1Accuracy:P1} should be >= 50%. Got {top1Correct}/{total}");
        Assert.True(coverage >= 0.5, $"Required coverage {coverage:P1} should be >= 50%");
    }

    private static IMappingEngine CreateMappingEngine()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddLogging();
        services.AddInferenceServices();
        var sp = services.BuildServiceProvider();
        return sp.GetRequiredService<IMappingEngine>();
    }
}
