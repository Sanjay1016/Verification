using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class WeightedScorerTests
{
    private static WeightedScorer CreateScorer()
    {
        var synonyms = SynonymDictionary.LoadFromJson("""{"groups":[["screen","display"],["ram","memory","ramsize"]]}""");
        var abbr = AbbreviationDictionary.Empty;
        var pipeline = new NormalizationPipeline(synonyms, abbr);
        return new WeightedScorer(pipeline);
    }

    [Fact]
    public void Compute_ExactMatch_ReturnsHighScore()
    {
        var scorer = CreateScorer();
        var r = scorer.Compute("Color", null, "Color", null);
        Assert.True(r.FinalScore >= 0.9);
    }

    [Fact]
    public void Compute_SynonymMatch_ReturnsGoodScore()
    {
        var scorer = CreateScorer();
        var r = scorer.Compute("SCRNSIZE", "Screen Size", "Screen_Size", "Screen Size");
        Assert.True(r.FinalScore >= 0.5);
    }

    [Fact]
    public void Compute_Unrelated_ReturnsLowScore()
    {
        var scorer = CreateScorer();
        var r = scorer.Compute("xyzabc", null, "processor", null);
        Assert.True(r.FinalScore < 0.5);
    }

    [Fact]
    public void Compute_ScoreInRangeZeroToOne()
    {
        var scorer = CreateScorer();
        var r = scorer.Compute("Screen_Size", null, "Display_Size", null);
        Assert.InRange(r.FinalScore, 0, 1);
    }

    [Fact]
    public void Compute_NullInput_ReturnsZero()
    {
        var scorer = CreateScorer();
        var r = scorer.Compute(null, null, "foo", null);
        Assert.Equal(0, r.FinalScore);
    }

    [Fact]
    public void Compute_RamVsMemory_SynonymHitTrue()
    {
        var scorer = CreateScorer();
        var r = scorer.Compute("RAMSIZE", null, "MEMORY", null);
        Assert.True(r.SynonymHit);
    }
}
