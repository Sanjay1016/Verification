using System.Xml;
using Microsoft.Extensions.Logging;

namespace QuiptMapping.Inference.XPath;

/// <summary>
/// Resolves the best XPath for a source attribute key given sample catalog XML.
/// Tries multiple known patterns and returns the first that matches.
/// </summary>
public class XPathResolver
{
    private readonly ILogger<XPathResolver>? _logger;

    public IReadOnlyList<string> XPathPatterns { get; init; } = new[]
    {
        "//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']/*[local-name()='string']",
        "//*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']/*[local-name()='string']",
        "//*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']/*[local-name()='string']",
        "//*[@name='{0}']/@value",
        "//*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']",
        "//*[local-name()='Attribute'][@Code='{0}']/*[local-name()='Value']"
    };

    public XPathResolver(ILogger<XPathResolver>? logger = null)
    {
        _logger = logger;
    }

    /// <summary>
    /// Tries to resolve an XPath for the given sourceKey against sample catalog XML.
    /// Returns (xpath, success). If no pattern matches, returns (first pattern with {0} substituted, false) and logs warning.
    /// </summary>
    public XPathResolutionResult Resolve(string sourceKey, string? sampleCatalogXml)
    {
        if (string.IsNullOrWhiteSpace(sourceKey))
        {
            return new XPathResolutionResult(null, false, "Source key is empty");
        }

        var fallbackXPath = string.Format(XPathPatterns[0], sourceKey);

        if (string.IsNullOrWhiteSpace(sampleCatalogXml))
        {
            return new XPathResolutionResult(fallbackXPath, false, "No sample XML provided; using default pattern");
        }

        try
        {
            using var reader = XmlReader.Create(new StringReader(sampleCatalogXml), new XmlReaderSettings { IgnoreWhitespace = true });
            var doc = new XmlDocument();
            doc.Load(reader);
            var nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("a", "http://schemas.microsoft.com/2003/10/Serialization/Arrays");
            nsmgr.AddNamespace("def", "http://schemas.quipt.com/api");

            foreach (var pattern in XPathPatterns)
            {
                var xpath = string.Format(pattern, sourceKey);
                try
                {
                    var node = doc.SelectSingleNode(xpath, nsmgr);
                    if (node != null && !string.IsNullOrWhiteSpace(node.InnerText?.Trim()))
                    {
                        return new XPathResolutionResult(xpath, true, null);
                    }
                    // Also try without namespace manager (patterns use local-name() so should work)
                    node = doc.SelectSingleNode(xpath);
                    if (node != null && !string.IsNullOrWhiteSpace(node.InnerText?.Trim()))
                    {
                        return new XPathResolutionResult(xpath, true, null);
                    }
                }
                catch (XmlException)
                {
                    continue;
                }
            }

            _logger?.LogWarning("No XPath pattern matched for source key {SourceKey} in sample XML", sourceKey);
            return new XPathResolutionResult(fallbackXPath, false, "No matching node found in sample XML; using default pattern");
        }
        catch (XmlException ex)
        {
            _logger?.LogWarning(ex, "Invalid sample XML for XPath resolution");
            return new XPathResolutionResult(fallbackXPath, false, $"Invalid XML: {ex.Message}");
        }
    }
}

/// <summary>
/// Result of XPath resolution attempt.
/// </summary>
public record XPathResolutionResult(string? XPath, bool Success, string? Warning);
