using System.Text;
using System.Xml;
using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;

namespace QuiptMapping.XsltGen;

// String-builds an XSLT 1.0 stylesheet that maps selected source XPaths into channel element names.

/// <summary>
/// Generates XSLT 1.0 stylesheets that transform Quipt catalog XML into channel listing format.
/// </summary>
public class XsltGenerator : IXsltGenerator
{
    private readonly ILogger<XsltGenerator> _logger;

    public XsltGenerator(ILogger<XsltGenerator> logger)
    {
        _logger = logger;
    }

    public string Generate(MappingResult mappingResult, XsltGeneratorOptions? options = null)
    {
        options ??= new XsltGeneratorOptions();

        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">");
        sb.AppendLine("  <xsl:output method=\"xml\" indent=\"yes\" encoding=\"utf-8\"/>");
        sb.AppendLine();

        // Default template: suppress unmatched nodes
        sb.AppendLine("  <xsl:template match=\"@*|node()\">");
        sb.AppendLine("    <xsl:apply-templates select=\"@*|node()\"/>");
        sb.AppendLine("  </xsl:template>");
        sb.AppendLine();

        // Root template
        sb.AppendLine("  <xsl:template match=\"/\">");
        if (options.WrapMultipleItems)
        {
            sb.AppendLine($"    <{options.MultipleItemsWrapperName}>");
            sb.AppendLine($"      <xsl:apply-templates select=\"{EscapeForXmlAttribute(options.ItemSelectorXPath)}\"/>");
            sb.AppendLine($"    </{options.MultipleItemsWrapperName}>");
        }
        else
        {
            sb.AppendLine($"      <xsl:apply-templates select=\"{EscapeForXmlAttribute(options.ItemSelectorXPath)}\"/>");
        }
        sb.AppendLine("  </xsl:template>");
        sb.AppendLine();

        // Item template: matches each item (Quipt uses InventoryVirtualResult)
        var itemMatch = options.ItemSelectorXPath.Contains("InventoryVirtualResult")
            ? "*[local-name()='InventoryVirtualResult']"
            : options.ItemSelectorXPath;
        sb.AppendLine($"  <xsl:template match=\"{EscapeForAttribute(itemMatch)}\">");
        sb.AppendLine($"    <{options.RootElementName}>");

        foreach (var mapping in mappingResult.Selected.Where(m => !m.NeedsReview || m.Score >= 0.5))
        {
            // Emit one value-of per accepted mapping; skip illegal XML names.
            var targetKey = XmlConvert.EncodeName(mapping.TargetKey);
            if (string.IsNullOrEmpty(targetKey))
            {
                _logger.LogWarning("Skipping mapping with invalid target key: {Key}", mapping.TargetKey);
                continue;
            }

            var xpath = string.Format(options.AttributeValueXPathPattern, mapping.SourceKey);

            sb.AppendLine($"      <{targetKey}>");
            sb.AppendLine($"        <xsl:value-of select=\"{EscapeForXmlAttribute(xpath)}\"/>");
            sb.AppendLine($"      </{targetKey}>");
        }

        sb.AppendLine($"    </{options.RootElementName}>");
        sb.AppendLine("  </xsl:template>");
        sb.AppendLine();

        sb.AppendLine("</xsl:stylesheet>");

        var xslt = sb.ToString();
        _logger.LogDebug("Generated XSLT ({Length} chars, {Count} mappings)", xslt.Length, mappingResult.Selected.Count);
        return xslt;
    }

    /// <summary>
    /// Escapes for use inside an XML attribute (double-quoted). Does NOT escape single quotes
    /// since that corrupts XPath string literals like 'InventoryVirtualResult'.
    /// </summary>
    private static string EscapeForXmlAttribute(string value)
    {
        return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }

    private static string EscapeForAttribute(string value)
    {
        return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
    }
}
