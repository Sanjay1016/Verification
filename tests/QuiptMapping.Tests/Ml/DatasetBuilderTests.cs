using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Adapters;
using QuiptMapping.Inference;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;
using QuiptMapping.Ml;
using Xunit;

namespace QuiptMapping.Tests.Ml;

public class DatasetBuilderTests
{
    [Fact]
    public void Build_ProducesPositivesAndNegatives_Deterministic()
    {
        var synPath = Path.Combine(AppContext.BaseDirectory, "config", "synonyms.json");
        if (!File.Exists(synPath))
            synPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "config", "synonyms.json");
        var abbrPath = Path.Combine(AppContext.BaseDirectory, "config", "abbreviations.json");
        if (!File.Exists(abbrPath))
            abbrPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "config", "abbreviations.json");

        var synonyms = File.Exists(synPath) ? SynonymDictionary.LoadFromFile(synPath) : SynonymDictionary.Empty;
        var abbr = File.Exists(abbrPath) ? AbbreviationDictionary.LoadFromFile(abbrPath) : AbbreviationDictionary.Empty;
        var pipe = new NormalizationPipeline(synonyms, abbr);
        var weighted = new WeightedScorer(pipe);
        var compat = new CompatibilityChecker(pipe);
        var fe = new FeatureExtractor(pipe, weighted, compat, abbr);
        var h = new HeuristicMatchScorer(weighted, compat);
        var builder = new DatasetBuilder(fe, h);

        var dir = AppContext.BaseDirectory;
        var quiptPath = Path.Combine(dir, "quipt-spec.json");
        if (!File.Exists(quiptPath))
            quiptPath = Path.Combine(FindProjectRoot(), "samples", "quipt-spec.json");
        var channelPath = Path.Combine(dir, "channel-spec.json");
        if (!File.Exists(channelPath))
            channelPath = Path.Combine(FindProjectRoot(), "samples", "channel-spec.json");
        var goldPath = Path.Combine(dir, "gold-mapping.json");
        if (!File.Exists(goldPath))
            goldPath = Path.Combine(FindProjectRoot(), "samples", "gold-mapping.json");

        var quipt = new QuiptSpecAdapter(NullLogger<QuiptSpecAdapter>.Instance).ParseJson(File.ReadAllText(quiptPath));
        var channel = new ChannelSpecAdapter(NullLogger<ChannelSpecAdapter>.Instance).ParseJson(File.ReadAllText(channelPath));

        var gold = DatasetBuilder.LoadGoldFile(goldPath);
        var ml = new MlConfig { RandomSeed = 42, NegativeSamplingPerPositive = 5, HardNegativeTopK = 2 };

        var outPath = Path.Combine(Path.GetTempPath(), "quipt_dataset_test.csv");
        builder.Build(gold, quipt, channel, outPath, ml);

        var lines = File.ReadAllLines(outPath);
        Assert.True(lines.Length > 2);
        var positives = lines.Skip(1).Count(l => l.EndsWith(",1") || l.EndsWith(",1\""));
        var negatives = lines.Skip(1).Count(l => l.EndsWith(",0") || l.EndsWith(",0\""));
        Assert.True(positives >= 10);
        Assert.True(negatives > positives);

        // Same seed -> same row count
        var outPath2 = Path.Combine(Path.GetTempPath(), "quipt_dataset_test2.csv");
        builder.Build(gold, quipt, channel, outPath2, ml);
        Assert.Equal(File.ReadAllText(outPath), File.ReadAllText(outPath2));
    }

    private static string FindProjectRoot()
    {
        var dir = Directory.GetCurrentDirectory();
        for (var i = 0; i < 6; i++)
        {
            if (File.Exists(Path.Combine(dir, "QuiptMapping.sln"))) return dir;
            dir = Directory.GetParent(dir)?.FullName ?? dir;
        }
        return Directory.GetCurrentDirectory();
    }
}
