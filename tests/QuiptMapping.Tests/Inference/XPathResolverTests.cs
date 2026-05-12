using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Inference.XPath;
using Xunit;

namespace QuiptMapping.Tests.Inference;

public class XPathResolverTests
{
    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "QuiptMapping.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return null;
    }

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

    [Fact]
    public void Resolve_RealSmartphonesFile_EXACTCOLOR_SucceedsWhenRepoPresent()
    {
        var root = FindRepoRoot();
        if (root == null) return;
        var path = Path.Combine(root, "data", "raw", "QuiptData", "Smartphones.xml");
        if (!File.Exists(path)) return;

        var xml = File.ReadAllText(path);
        var resolver = new XPathResolver(NullLogger<XPathResolver>.Instance);
        var result = resolver.Resolve("EXACTCOLOR", xml);
        Assert.True(result.Success);
        Assert.Null(result.Warning);
        Assert.Contains("EXACTCOLOR", result.XPath!, StringComparison.Ordinal);
        Assert.Contains("string", result.XPath!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryReadQuiptValueNode_ReadsPrefixedStringChild()
    {
        var doc = new System.Xml.XmlDocument();
        doc.LoadXml("""
            <Value xmlns:a="http://schemas.microsoft.com/2003/10/Serialization/Arrays">
              <a:string>Black</a:string>
            </Value>
            """);
        Assert.True(XPathResolver.TryReadQuiptValueNode(doc.DocumentElement!, out var t));
        Assert.Equal("Black", t);
    }
}
