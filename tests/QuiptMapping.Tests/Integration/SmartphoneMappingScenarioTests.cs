using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Adapters;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;
using QuiptMapping.Inference.XPath;
using Xunit;
using Xunit.Abstractions;

namespace QuiptMapping.Tests.Integration;

/// <summary>
/// Heuristic-only smartphone → eBay mapping against repo <c>Smartphones.xml</c> and sample specs.
/// </summary>
public class SmartphoneMappingScenarioTests
{
    private readonly ITestOutputHelper _out;

    public SmartphoneMappingScenarioTests(ITestOutputHelper output) => _out = output;

    private static string? FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "QuiptMapping.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return null;
    }

    [Fact]
    public void Smartphones_eBay_heuristic_mapping_report()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);

        var xmlPath = Path.Combine(root, "data", "raw", "QuiptData", "Smartphones.xml");
        var quiptPath = Path.Combine(root, "samples", "catalog", "quipt-smartphones.json");
        var channelPath = Path.Combine(root, "samples", "catalog", "channel-ebay-smartphones.json");
        var synPath = Path.Combine(root, "config", "synonyms.json");
        var abbrPath = Path.Combine(root, "config", "abbreviations.json");

        Assert.True(File.Exists(xmlPath));
        Assert.True(File.Exists(quiptPath));
        Assert.True(File.Exists(channelPath));

        var sampleXml = File.ReadAllText(xmlPath);
        var quiptJson = File.ReadAllText(quiptPath);
        var channelJson = File.ReadAllText(channelPath);

        var synonyms = File.Exists(synPath) ? SynonymDictionary.LoadFromFile(synPath) : SynonymDictionary.Empty;
        var abbrev = File.Exists(abbrPath) ? AbbreviationDictionary.LoadFromFile(abbrPath) : AbbreviationDictionary.Empty;
        var pipeline = new NormalizationPipeline(synonyms, abbrev);
        var weighted = new WeightedScorer(pipeline);
        var compatibility = new CompatibilityChecker(pipeline);
        var heuristic = new HeuristicMatchScorer(weighted, compatibility);
        var engine = new MappingEngine(
            NullLogger<MappingEngine>.Instance,
            heuristic,
            compatibility,
            new XPathResolver(NullLogger<XPathResolver>.Instance));

        var quiptAdapter = new QuiptSpecAdapter(NullLogger<QuiptSpecAdapter>.Instance);
        var channelAdapter = new ChannelSpecAdapter(NullLogger<ChannelSpecAdapter>.Instance);
        CategoryModel source = quiptAdapter.ParseJson(quiptJson);
        CategoryModel target = channelAdapter.ParseJson(channelJson);

        const double threshold = 0.72;
        var result = engine.ComputeMappings(source, target, threshold, sampleXml);

        var selected = result.Selected;
        var withXpathWarning = selected.Where(m => m.Diagnostics != null && m.Diagnostics.ContainsKey("xpath_warning")).ToList();
        var needsReview = selected.Where(m => m.NeedsReview).ToList();
        var emptySampleFlag = selected.Where(m => m.Diagnostics != null && m.Diagnostics.ContainsKey("xpath_verified_empty_sample")).ToList();

        var colorMap = selected.FirstOrDefault(m => string.Equals(m.TargetKey, "Color", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(colorMap);
        Assert.Equal("EXACTCOLOR", colorMap!.SourceKey);
        Assert.False(colorMap.Diagnostics?.ContainsKey("xpath_warning") == true, "EXACTCOLOR should resolve in Smartphones.xml without xpath_warning");

        foreach (var m in selected.Where(m => m.SourceKey is "EXACTCOLOR" or "GENERICCOLOR" or "RAMSIZE" or "MODELNBR"))
            Assert.False(m.Diagnostics?.ContainsKey("xpath_warning") == true, $"Source {m.SourceKey} exists in sample XML and should resolve");

        var report = new
        {
            threshold,
            selectedCount = selected.Count,
            selected = selected.Select(m => new
            {
                m.SourceKey,
                m.TargetKey,
                score = Math.Round(m.Score, 4),
                m.NeedsReview,
                xpathWarning = m.Diagnostics?.ContainsKey("xpath_warning") == true,
                emptySample = m.Diagnostics?.ContainsKey("xpath_verified_empty_sample") == true
            }),
            unmappedSource = result.UnmappedSource,
            unmappedRequired = result.UnmappedRequiredTarget,
            xpathWarningCount = withXpathWarning.Count,
            needsReviewCount = needsReview.Count,
            emptySampleVerifiedCount = emptySampleFlag.Count
        };

        _out.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));

        Assert.True(colorMap.Score >= threshold, $"EXACTCOLOR→Color should meet threshold (got {colorMap.Score})");
    }
}
