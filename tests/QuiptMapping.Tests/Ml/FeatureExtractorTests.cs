using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;
using QuiptMapping.Ml;
using Xunit;

namespace QuiptMapping.Tests.Ml;

public class FeatureExtractorTests
{
    private static FeatureExtractor CreateExtractor()
    {
        var syn = SynonymDictionary.LoadFromJson("""{"groups":[["a","b"]]}""");
        var abbr = AbbreviationDictionary.LoadFromJson("""{"abbreviations":{"mem":"memory"}}""");
        var pipe = new NormalizationPipeline(syn, abbr);
        return new FeatureExtractor(pipe, new WeightedScorer(pipe), new CompatibilityChecker(pipe), abbr);
    }

    [Fact]
    public void Extract_SameKey_DeterministicHighJaccard()
    {
        var fe = CreateExtractor();
        var s = new AttributeModel { Key = "RAMSIZE", DisplayName = "RAM", DataType = AttributeDataType.Number };
        var t = new AttributeModel { Key = "RAMSIZE", DisplayName = "RAM", DataType = AttributeDataType.Number };
        var (vec, _) = fe.Extract(s, t);
        Assert.Equal(FeatureExtractor.FeatureCount, vec.Length);
        Assert.True(vec[0] >= 0.99f, "token jaccard");
    }

    [Fact]
    public void Extract_UnrelatedKeys_LowerScore()
    {
        var fe = CreateExtractor();
        var s = new AttributeModel { Key = "XYZ123", DataType = AttributeDataType.String };
        var t = new AttributeModel { Key = "ABC999", DataType = AttributeDataType.String };
        var (vec, _) = fe.Extract(s, t);
        Assert.True(vec[0] < 0.5f);
    }
}
