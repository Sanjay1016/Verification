using QuiptMapping.Inference.Config;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class SynonymDictionaryTests
{
    [Fact]
    public void LoadFromJson_ParsesGroups()
    {
        var json = """{"groups":[["screen","display","monitor"],["color","colour"]]}""";
        var dict = SynonymDictionary.LoadFromJson(json);
        Assert.True(dict.AreSynonyms("screen", "display"));
        Assert.True(dict.AreSynonyms("color", "colour"));
        Assert.False(dict.AreSynonyms("screen", "color"));
    }

    [Fact]
    public void GetCanonical_ReturnsFirstInGroup()
    {
        var json = """{"groups":[["screen","display"]]}""";
        var dict = SynonymDictionary.LoadFromJson(json);
        Assert.Equal("screen", dict.GetCanonical("display"));
        Assert.Equal("screen", dict.GetCanonical("screen"));
    }

    [Fact]
    public void GetSynonyms_ReturnsAllInGroup()
    {
        var json = """{"groups":[["a","b","c"]]}""";
        var dict = SynonymDictionary.LoadFromJson(json);
        var syns = dict.GetSynonyms("b");
        Assert.Contains("a", syns);
        Assert.Contains("b", syns);
        Assert.Contains("c", syns);
    }

    [Fact]
    public void Empty_HandlesUnknownTerms()
    {
        var dict = SynonymDictionary.Empty;
        Assert.Equal("foo", dict.GetCanonical("foo"));
        Assert.Single(dict.GetSynonyms("foo"));
    }

    [Fact]
    public void LoadFromJson_ParsesPerCategoryGroups()
    {
        var json = """
            {"groups":[["a","b"]],"categories":{"mobile":{"groups":[["x","y","z"]]}}}
            """;
        var dict = SynonymDictionary.LoadFromJson(json);
        Assert.Equal("a", dict.GetCanonical("b"));
        Assert.Equal("x", dict.GetCanonical("y", "mobile"));
        Assert.Equal("x", dict.GetCanonical("z", "mobile"));
        Assert.Equal("z", dict.GetCanonical("z"));
        Assert.True(dict.AreSynonyms("y", "z", "mobile"));
        Assert.False(dict.AreSynonyms("y", "z"));
    }
}
