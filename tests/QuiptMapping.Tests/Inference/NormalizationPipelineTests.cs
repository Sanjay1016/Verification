using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class NormalizationPipelineTests
{
    private static NormalizationPipeline CreatePipeline()
    {
        var synonyms = SynonymDictionary.LoadFromJson("""{"groups":[["screen","display"],["color","colour"],["storage","capacity"]]}""");
        var abbr = AbbreviationDictionary.LoadFromJson("""{"abbreviations":{"diag":"diagonal","mem":"memory","qty":"quantity"}}""");
        return new NormalizationPipeline(synonyms, abbr);
    }

    [Fact]
    public void Normalize_LowercasesAndAppliesSynonyms()
    {
        var p = CreatePipeline();
        var r = p.Normalize("Screen Size");
        // Synonyms normalize to canonical form; screen/display both -> screen
        Assert.Contains("screen", r);
    }

    [Fact]
    public void Normalize_SplitsSnakeCase()
    {
        var p = CreatePipeline();
        var tokens = p.GetNormalizedTokens("screen_size");
        Assert.Contains("screen", tokens);
        Assert.Contains("size", tokens);
    }

    [Fact]
    public void Normalize_ExpandsAbbreviations()
    {
        var p = CreatePipeline();
        var r = p.Normalize("diag size");
        Assert.Contains("diagonal", r);
    }

    [Fact]
    public void Normalize_NumberUnit_Collapses()
    {
        var p = CreatePipeline();
        var r = p.Normalize("16 GB");
        Assert.Contains("16gb", r);
    }

    [Fact]
    public void Normalize_StemsPlural()
    {
        var p = CreatePipeline();
        var r = p.Normalize("displays");
        // "displays" stems to "display" (plural removal)
        Assert.Contains("display", r);
    }

    [Fact]
    public void Normalize_HandlesNull()
    {
        var p = CreatePipeline();
        Assert.Empty(p.Normalize(null));
        Assert.Empty(p.GetNormalizedTokens(null));
    }
}
