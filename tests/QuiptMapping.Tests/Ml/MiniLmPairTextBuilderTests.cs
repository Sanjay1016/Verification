using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;
using QuiptMapping.Ml;
using Xunit;

namespace QuiptMapping.Tests.Ml;

public class MiniLmPairTextBuilderTests
{
    [Fact]
    public void BuildLeft_includes_category_code_name_type()
    {
        var src = new CategoryModel
        {
            Id = "laptops",
            Name = "Laptops",
            Attributes = Array.Empty<AttributeModel>(),
        };
        var source = new AttributeModel
        {
            Key = "RAMSIZE",
            DisplayName = "RAM",
            DataType = AttributeDataType.Number,
            Required = false,
        };
        var ctx = new MatchScoringContext { SourceCategory = src, CategoryId = "laptops" };
        var text = MiniLmPairTextBuilder.BuildLeft(source, ctx);
        Assert.Contains("Quipt", text);
        Assert.Contains("laptops", text);
        Assert.Contains("RAMSIZE", text);
        Assert.Contains("RAM", text);
        Assert.Contains("number", text);
    }

    [Fact]
    public void BuildRight_includes_channel_category_attribute()
    {
        var tgt = new CategoryModel
        {
            Id = "ebay-177",
            Name = "Laptops",
            Attributes = Array.Empty<AttributeModel>(),
        };
        var target = new AttributeModel
        {
            Key = "processor",
            DisplayName = "CPU",
            DataType = AttributeDataType.String,
            Required = true,
        };
        var ctx = new MatchScoringContext
        {
            TargetCategory = tgt,
            ChannelId = "eBay",
        };
        var text = MiniLmPairTextBuilder.BuildRight(target, ctx);
        Assert.Contains("eBay", text);
        Assert.Contains("Laptops", text);
        Assert.Contains("processor", text);
        Assert.Contains("true", text);
    }
}
