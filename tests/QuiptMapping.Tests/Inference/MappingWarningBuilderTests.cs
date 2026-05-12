using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Diagnostics;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class MappingWarningBuilderTests
{
    [Fact]
    public void InferSampleQuiptCategoryKey_detects_laptops_from_notebook_codes()
    {
        var xml = "<root><Catalog><Attributes><Attribute><Code>NOTEBOOKFORMFACT</Code></Attribute></Attributes></Catalog></root>";
        Assert.Equal("laptops", MappingWarningBuilder.InferSampleQuiptCategoryKey(xml));
    }

    [Fact]
    public void InferSampleQuiptCategoryKey_detects_desktops_before_laptop_ambiguous()
    {
        var xml = "<Code>DESKTOPOS</Code>";
        Assert.Equal("desktops", MappingWarningBuilder.InferSampleQuiptCategoryKey(xml));
    }

    [Fact]
    public void InferSampleQuiptCategoryKey_detects_smartphones_from_network_codes()
    {
        var xml = "<root><Code>NETWORKPROVIDER</Code><Code>CELLULARNETWORK</Code></root>";
        Assert.Equal("smartphones", MappingWarningBuilder.InferSampleQuiptCategoryKey(xml));
    }

    [Fact]
    public void Build_emits_category_mismatch_when_spec_and_sample_diverge()
    {
        var source = new CategoryModel { Id = "smartphones", Name = "Smartphones", Attributes = new List<AttributeModel>() };
        var target = new CategoryModel { Id = "9355", Name = "eBay", Attributes = new List<AttributeModel>() };
        var sample = "<Code>DESKTOPOS</Code><Code>DESKTOPFORMFACT</Code>";
        var mappings = new MappingResult
        {
            Selected = new List<MappingCandidate>(),
            UnmappedSource = Array.Empty<string>(),
            UnmappedRequiredTarget = Array.Empty<string>()
        };
        var w = MappingWarningBuilder.Build(source, target, sample, mappings, "smartphones", "9355", null);
        Assert.Contains(w, x => x.Contains("mismatch", StringComparison.OrdinalIgnoreCase));
    }
}
