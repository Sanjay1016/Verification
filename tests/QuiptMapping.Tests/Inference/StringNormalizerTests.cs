using QuiptMapping.Inference;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class StringNormalizerTests
{
    [Theory]
    [InlineData("Screen Size", "display size")]
    [InlineData("SCRNSIZE", "display")]
    [InlineData("colour", "color")]
    [InlineData("Colour", "color")]
    [InlineData("item_weight", "item mass")]
    [InlineData("RAM_Size", "memory size")]
    public void Normalize_AppliesSynonyms(string input, string expectedContains)
    {
        var result = StringNormalizer.Normalize(input);
        Assert.Contains(expectedContains.Split(' '), word => result.Contains(word));
    }

    [Fact]
    public void Normalize_Lowercases()
    {
        var result = StringNormalizer.Normalize("SCREEN SIZE");
        Assert.DoesNotContain("SCREEN", result);
        Assert.Contains("display", result);
    }

    [Fact]
    public void Normalize_HandlesNull()
    {
        var result = StringNormalizer.Normalize(null);
        Assert.Empty(result);
    }

    [Fact]
    public void Tokenize_SplitsOnUnderscoresAndHyphens()
    {
        var tokens = StringNormalizer.Tokenize("screen_size-display");
        Assert.Contains("screen", tokens);
        Assert.Contains("size", tokens);
        Assert.Contains("display", tokens);
    }

    [Fact]
    public void Tokenize_RemovesPunctuation()
    {
        var tokens = StringNormalizer.Tokenize("Screen (Size)");
        Assert.DoesNotContain("(", tokens);
        Assert.DoesNotContain(")", tokens);
    }
}
