using System.Diagnostics.CodeAnalysis;
using System.Xml;
using System.Xml.XPath;
using Microsoft.Extensions.Logging;

namespace QuiptMapping.Inference.XPath;

// Locates best XPath for a Quipt attribute code against sample listing XML (patterns then walk).

/// <summary>
/// Resolves the best XPath for a source attribute key given sample catalog XML.
/// Tries multiple known patterns, then a document walk, and returns whether a non-empty sample value was seen.
/// </summary>
public class XPathResolver
{
    private readonly ILogger<XPathResolver>? _logger;

    /// <summary>
    /// XPath 1.0 leaf under <c>Value</c> for common WCF serialization array / primitive children (local-name only).
    /// Keep in sync with <c>QuiptMapping.XsltGen.XsltGeneratorOptions.AttributeValueXPathPattern</c>.
    /// </summary>
    public const string TypedValueLeafSelector =
        "*[local-name()='string' or local-name()='int' or local-name()='long' or local-name()='boolean' or local-name()='double' or local-name()='dateTime' or local-name()='decimal']";

    /// <summary>
    /// Full XPath from document root to the first typed value child (for diagnostics / API).
    /// </summary>
    public static string FormatCatalogTypedValueXPath(string sourceKey) =>
        $"//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{EscapeXPathLiteral(sourceKey)}']/*[local-name()='Value']/{TypedValueLeafSelector}";

    /// <summary>
    /// XPath relative to an <c>InventoryVirtualResult</c> item (matches default XSLT generator).
    /// </summary>
    public static string FormatRelativeCatalogTypedValueXPath(string sourceKey) =>
        $".//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{EscapeXPathLiteral(sourceKey)}']/*[local-name()='Value']/{TypedValueLeafSelector}";

    private static string EscapeXPathLiteral(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;
        return key.Replace("'", "''", StringComparison.Ordinal);
    }

    /// <summary>
    /// XPath patterns (with <c>{0}</c> = source key) evaluated with <see cref="TryFindNonEmptyValue"/>.
    /// </summary>
    public IReadOnlyList<string> XPathPatterns { get; init; } = new[]
    {
        $"//*[local-name()='InventoryVirtualResult']//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{{0}}']/*[local-name()='Value']/{TypedValueLeafSelector}",
        $"//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{{0}}']/*[local-name()='Value']/{TypedValueLeafSelector}",
        $"//*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{{0}}']/*[local-name()='Value']/{TypedValueLeafSelector}",
        $"//*[local-name()='Attribute'][*[local-name()='Code']='{{0}}']/*[local-name()='Value']/{TypedValueLeafSelector}",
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
    /// </summary>
    /// <param name="sourceKey">Quipt attribute code.</param>
    /// <param name="sampleCatalogXml">Sample listing XML (may be full <c>ArrayOfInventoryVirtualResult</c>).</param>
    public XPathResolutionResult Resolve(string sourceKey, string? sampleCatalogXml)
    {
        // Empty key cannot resolve; still useful to return a typed default pattern for generators.
        if (string.IsNullOrWhiteSpace(sourceKey))
        {
            return new XPathResolutionResult(null, false, "Source key is empty", false);
        }

        var fallbackXPath = FormatCatalogTypedValueXPath(sourceKey);

        if (string.IsNullOrWhiteSpace(sampleCatalogXml))
        {
            return new XPathResolutionResult(fallbackXPath, false, "No sample XML provided; using default pattern", false);
        }

        // Load XML once, register common namespaces, try ordered patterns, then DOM walk fallback.
        try
        {
            using var reader = XmlReader.Create(new StringReader(sampleCatalogXml), new XmlReaderSettings { IgnoreWhitespace = true });
            var doc = new XmlDocument();
            doc.Load(reader);
            var nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("a", "http://schemas.microsoft.com/2003/10/Serialization/Arrays");
            nsmgr.AddNamespace("def", "http://schemas.quipt.com/api");
            nsmgr.AddNamespace("i", "http://www.w3.org/2001/XMLSchema-instance");

            foreach (var pattern in XPathPatterns)
            {
                var xpath = string.Format(pattern, sourceKey);
                try
                {
                    // First pattern that yields a non-empty typed value wins.
                    if (TryFindNonEmptyValue(doc, xpath, nsmgr, out var matchedXPath))
                        return new XPathResolutionResult(matchedXPath, true, null, true);
                }
                catch (XmlException)
                {
                    // Broken pattern for this document: skip and continue.
                    continue;
                }
            }

            if (TryWalkResolveAttributeValue(doc, sourceKey, out var walkNonEmpty))
                return new XPathResolutionResult(fallbackXPath, true, null, walkNonEmpty);

            _logger?.LogWarning("No XPath pattern matched for source key {SourceKey} in sample XML", sourceKey);
            return new XPathResolutionResult(fallbackXPath, false, "No matching node found in sample XML; using default pattern", false);
        }
        // Invalid sample payload: still return default XPath with warning for telemetry.
        catch (XmlException ex)
        {
            _logger?.LogWarning(ex, "Invalid sample XML for XPath resolution");
            return new XPathResolutionResult(fallbackXPath, false, $"Invalid XML: {ex.Message}", false);
        }
    }

    /// <summary>
    /// Walks all <c>Attribute</c> elements, matches <c>Code</c> to <paramref name="sourceKey"/> (case-insensitive),
    /// and returns success if at least one matching attribute exists with a <c>Value</c> node (even if empty),
    /// setting <paramref name="sampleNonEmpty"/> when any occurrence has readable text.
    /// </summary>
    private static bool TryWalkResolveAttributeValue(XmlDocument doc, string sourceKey, out bool sampleNonEmpty)
    {
        sampleNonEmpty = false;
        var nodes = doc.SelectNodes("//*[local-name()='Attribute']");
        if (nodes == null) return false;

        // Walk every Attribute: match Code (case-insensitive), then inspect Value children for text.
        var foundCode = false;
        foreach (XmlNode? attr in nodes)
        {
            if (attr?.NodeType != XmlNodeType.Element) continue;
            var codeEl = FindFirstChildElement(attr, "Code");
            if (codeEl == null) continue;
            if (!string.Equals(codeEl.InnerText?.Trim(), sourceKey.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            foundCode = true;
            var valEl = FindFirstChildElement(attr, "Value");
            if (valEl == null) continue;
            if (IsNilElement(valEl)) continue;
            if (TryReadQuiptValueNode(valEl, out var t) && !string.IsNullOrWhiteSpace(t))
                sampleNonEmpty = true;
        }

        return foundCode;
    }

    private static XmlElement? FindFirstChildElement(XmlNode parent, string localName)
    {
        foreach (XmlNode child in parent.ChildNodes)
        {
            if (child.NodeType == XmlNodeType.Element && string.Equals(child.LocalName, localName, StringComparison.Ordinal))
                return (XmlElement)child;
        }

        return null;
    }

    private static bool TryFindNonEmptyValue(XmlDocument doc, string xpath, XmlNamespaceManager nsmgr, out string matchedXPath)
    {
        matchedXPath = xpath;

        XmlNodeList? nodes;
        try
        {
            // Prefer namespace-aware selection; fall back to no NS manager on XPathException.
            nodes = doc.SelectNodes(xpath, nsmgr) ?? doc.SelectNodes(xpath);
        }
        catch (XPathException)
        {
            nodes = doc.SelectNodes(xpath);
        }

        if (nodes != null)
        {
            foreach (XmlNode? n in nodes)
            {
                if (n == null) continue;
                // Value containers delegate to Quipt typed child parsing; else use raw InnerText.
                if (IsValueContainer(n))
                {
                    if (TryReadQuiptValueNode(n, out var t) && !string.IsNullOrWhiteSpace(t))
                        return true;
                }
                else if (!string.IsNullOrWhiteSpace(n.InnerText?.Trim()))
                    return true;
            }
        }

        return false;
    }

    private static bool IsValueContainer(XmlNode n) =>
        n.NodeType == XmlNodeType.Element && string.Equals(n.LocalName, "Value", StringComparison.Ordinal);

    /// <summary>
    /// Reads text from a Quipt <c>Value</c> element (typed children or first non-empty element text).
    /// </summary>
    public static bool TryReadQuiptValueNode(XmlNode valueNode, [NotNullWhen(true)] out string? text)
    {
        text = null;
        if (valueNode.NodeType != XmlNodeType.Element) return false;
        if (IsNilElement(valueNode)) return false;

        // Prefer WCF-typed children (string, int, ...) before falling back to any element text.
        foreach (XmlNode child in valueNode.ChildNodes)
        {
            if (child.NodeType != XmlNodeType.Element) continue;
            var ln = child.LocalName;
            if (ln is "string" or "int" or "long" or "boolean" or "double" or "dateTime" or "decimal")
            {
                var t = child.InnerText?.Trim();
                if (!string.IsNullOrWhiteSpace(t))
                {
                    text = t;
                    return true;
                }
            }
        }

        // Any other element with non-empty text inside the Value subtree.
        foreach (XmlNode child in valueNode.ChildNodes)
        {
            if (child.NodeType != XmlNodeType.Element) continue;
            var t = child.InnerText?.Trim();
            if (!string.IsNullOrWhiteSpace(t))
            {
                text = t;
                return true;
            }
        }

        return false;
    }

    private static bool IsNilElement(XmlNode n)
    {
        // xsi:nil='true' means explicit null — treat as empty for sampling purposes.
        if (n.Attributes == null) return false;
        foreach (XmlAttribute a in n.Attributes)
        {
            if (a.LocalName == "nil" && string.Equals(a.NamespaceURI, "http://www.w3.org/2001/XMLSchema-instance", StringComparison.Ordinal))
                return string.Equals(a.Value, "true", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}

/// <summary>
/// Result of XPath resolution attempt.
/// </summary>
/// <param name="SampleValueNonEmpty">True when sample XML contained a non-empty value for this code (or pattern match).</param>
public record XPathResolutionResult(string? XPath, bool Success, string? Warning, bool SampleValueNonEmpty);
