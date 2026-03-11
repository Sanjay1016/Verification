using QuiptMapping.Inference;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class SimilarityScorerTests
{
    [Theory]
    [InlineData("screen size", "screen size", 0.9)]  // Exact/near exact
    [InlineData("Screen_Size", "screen_size", 0.9)]  // Same tokens
    [InlineData("SCRNSIZE", "display", 0.5)]         // Synonym
    [InlineData("RAMSIZE", "RAM_Size", 0.9)]         // Same concept
    public void ComputeSimilarity_ReturnsReasonableScores(string s1, string s2, double minExpected)
    {
        var score = SimilarityScorer.ComputeSimilarity(s1, s2);
        Assert.True(score >= minExpected - 0.2, $"Expected >= {minExpected - 0.2}, got {score}");
    }

    [Fact]
    public void ComputeSimilarity_ExactMatch_ReturnsHighScore()
    {
        var score = SimilarityScorer.ComputeSimilarity("Color", "Color");
        Assert.True(score >= 0.95);
    }

    [Fact]
    public void ComputeSimilarity_Unrelated_ReturnsLowScore()
    {
        var score = SimilarityScorer.ComputeSimilarity("xyzabc", "processor");
        Assert.True(score < 0.5);
    }

    [Fact]
    public void LevenshteinDistance_Exact_ReturnsZero()
    {
        var d = SimilarityScorer.LevenshteinDistance("test", "test");
        Assert.Equal(0, d);
    }

    [Fact]
    public void LevenshteinDistance_OneCharDiff_ReturnsOne()
    {
        var d = SimilarityScorer.LevenshteinDistance("test", "tost");
        Assert.Equal(1, d);
    }

    [Fact]
    public void ComputeTokenOverlap_Identical_ReturnsOne()
    {
        var tokens = new[] { "screen", "size" };
        var overlap = SimilarityScorer.ComputeTokenOverlap(tokens, tokens);
        Assert.Equal(1.0, overlap);
    }
}
