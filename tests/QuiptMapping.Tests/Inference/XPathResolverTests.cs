using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Inference.XPath;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class XPathResolverTests
{
    private const string SampleXml = """
        <ArrayOfInventoryVirtualResult xmlns="http://schemas.quipt.com/api" xmlns:a="http://schemas.microsoft.com/2003/10/Serialization/Arrays">
          <InventoryVirtualResult>
            <Catalog>
              <Attributes>
                <Attribute><Code>RAMSIZE</Code><Value><a:string>16</a:string></Value></Attribute>
                <Attribute><Code>GENERICCOLOR</Code><Value><a:string>Black</a:string></Value></Attribute>
              </Attributes>
            </Catalog>
          </InventoryVirtualResult>
        </ArrayOfInventoryVirtualResult>
        """;

    [Fact]
    public void Resolve_FindsMatchingNode_Success()
    {
        var resolver = new XPathResolver(NullLogger<XPathResolver>.Instance);
        var result = resolver.Resolve("RAMSIZE", SampleXml);
        Assert.True(result.Success);
        Assert.NotNull(result.XPath);
        Assert.Null(result.Warning);
    }

    [Fact]
    public void Resolve_NonExistentKey_ReturnsFallbackWithWarning()
    {
        var resolver = new XPathResolver(NullLogger<XPathResolver>.Instance);
        var result = resolver.Resolve("NONEXISTENT", SampleXml);
        Assert.False(result.Success);
        Assert.NotNull(result.XPath);
        Assert.NotNull(result.Warning);
    }

    [Fact]
    public void Resolve_NoSampleXml_ReturnsFallback()
    {
        var resolver = new XPathResolver(NullLogger<XPathResolver>.Instance);
        var result = resolver.Resolve("RAMSIZE", null);
        Assert.False(result.Success);
        Assert.Contains("RAMSIZE", result.XPath!);
    }
}
