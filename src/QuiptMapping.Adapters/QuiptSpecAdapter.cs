using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;

namespace QuiptMapping.Adapters;

// Parses Quipt JSON/XML into CategoryModel by trying known shapes, then heuristics.

/// <summary>
/// Parses Quipt spec JSON/XML into canonical CategoryModel.
/// Supports simple schema; infers structure from attribute lists when format is unknown.
/// </summary>
public class QuiptSpecAdapter : ISpecAdapter
{
    private readonly ILogger<QuiptSpecAdapter> _logger;

    public QuiptSpecAdapter(ILogger<QuiptSpecAdapter> logger)
    {
        _logger = logger;
    }

    public CategoryModel ParseJson(string json)
    {
        // Parse root JSON and route to the first matching schema (taxonomy, generic, inferred).
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Quipt taxonomy: categoryId + aspects/itemAspects.
            if (root.TryGetProperty("categoryId", out _))
            {
                return ParseQuiptTaxonomyJson(root);
            }

            // Generic spec object with a top-level attributes array.
            if (root.TryGetProperty("attributes", out var attrsEl))
            {
                return ParseGenericSpecJson(root);
            }

            // Last resort: walk properties and pull attribute-like arrays.
            return InferFromJson(root);
        }
        // Bad JSON: log and rethrow as a single argument error for callers.
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "JSON parse failed, attempting XML");
            throw new ArgumentException($"Invalid JSON: {ex.Message}", ex);
        }
    }

    public CategoryModel ParseXml(string xml)
    {
        // Load XML and choose Quipt catalog, generic attribute list, or inferred nodes.
        try
        {
            var doc = XDocument.Parse(xml);
            var root = doc.Root ?? throw new ArgumentException("Empty XML document");

            // Quipt-style repeated Attribute elements under the catalog.
            var attributes = root.Descendants()
                .Where(e => e.Name.LocalName == "Attribute")
                .ToList();

            if (attributes.Count > 0)
            {
                return ParseQuiptCatalogXml(root, attributes);
            }

            // Case-insensitive Attribute nodes (generic channel/XML dumps).
            var genericAttrs = root.Descendants()
                .Where(e => e.Name.LocalName == "Attribute" || e.Name.LocalName == "attribute")
                .ToList();

            if (genericAttrs.Count > 0)
            {
                return ParseGenericSpecXml(root, genericAttrs);
            }

            // Heuristic: descendants under Attributes/AttributeList parents.
            return InferFromXml(root);
        }
        // Malformed XML: log and wrap for consistent error surface.
        catch (XmlException ex)
        {
            _logger.LogWarning(ex, "XML parse failed");
            throw new ArgumentException($"Invalid XML: {ex.Message}", ex);
        }
    }

    private static CategoryModel ParseQuiptTaxonomyJson(JsonElement root)
    {
        // Category id/name from taxonomy root; attributes from aspects or itemAspects arrays.
        var id = root.TryGetProperty("categoryId", out var c) ? c.GetString() ?? "unknown" : "unknown";
        var name = root.TryGetProperty("categoryName", out var n) ? n.GetString() : null;
        var attrs = new List<AttributeModel>();

        if (root.TryGetProperty("aspects", out var aspects) || root.TryGetProperty("itemAspects", out aspects))
        {
            // Each aspect row becomes an AttributeModel (key normalization + required flag).
            foreach (var a in aspects.EnumerateArray())
            {
                var key = a.TryGetProperty("localizedAspectName", out var ln) ? ln.GetString()
                    : a.TryGetProperty("name", out var n2) ? n2.GetString()
                    : a.TryGetProperty("key", out var k) ? k.GetString()
                    : null;
                if (string.IsNullOrEmpty(key)) continue;

                var normalizedKey = NormalizeKey(key);
                attrs.Add(new AttributeModel
                {
                    Key = normalizedKey,
                    DisplayName = key,
                    DataType = AttributeDataType.String,
                    Required = a.TryGetProperty("required", out var r) && r.GetBoolean()
                });
            }
        }

        return new CategoryModel { Id = id, Name = name ?? id, Attributes = attrs };
    }

    private static CategoryModel ParseGenericSpecJson(JsonElement root)
    {
        // Explicit id/name and strongly-typed attribute rows (dataType, enumValues, unit).
        var id = root.TryGetProperty("id", out var i) ? i.GetString() ?? "default" : "default";
        var name = root.TryGetProperty("name", out var n) ? n.GetString() : id;
        var attrs = new List<AttributeModel>();

        foreach (var a in root.GetProperty("attributes").EnumerateArray())
        {
            var key = a.TryGetProperty("key", out var k) ? k.GetString()
                : a.TryGetProperty("name", out var n2) ? n2.GetString()
                : null;
            if (string.IsNullOrEmpty(key)) continue;

            var dataTypeStr = a.TryGetProperty("dataType", out var dt) ? dt.GetString() : "string";
            var dataType = ParseDataType(dataTypeStr);

            attrs.Add(new AttributeModel
            {
                Key = NormalizeKey(key),
                DisplayName = a.TryGetProperty("displayName", out var dn) ? dn.GetString() : key,
                DataType = dataType,
                Required = a.TryGetProperty("required", out var r) && r.GetBoolean(),
                Unit = a.TryGetProperty("unit", out var u) ? u.GetString() : null,
                EnumValues = a.TryGetProperty("enumValues", out var ev) ? ev.EnumerateArray().Select(x => x.GetString()).Where(x => x != null).Cast<string>().ToList() : null
            });
        }

        return new CategoryModel { Id = id, Name = name ?? id, Attributes = attrs };
    }

    private static CategoryModel InferFromJson(JsonElement root)
    {
        // Scan top-level properties for the first array named like "attributes".
        var attrs = new List<AttributeModel>();
        foreach (var prop in root.EnumerateObject())
        {
            if (prop.Name.Equals("attributes", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in prop.Value.EnumerateArray())
                {
                    var key = a.TryGetProperty("key", out var k) ? k.GetString() : a.TryGetProperty("Code", out var c) ? c.GetString() : a.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (!string.IsNullOrEmpty(key))
                        attrs.Add(new AttributeModel { Key = NormalizeKey(key), DisplayName = key });
                }
                break;
            }
        }
        return new CategoryModel { Id = "inferred", Name = "Inferred", Attributes = attrs };
    }

    private static CategoryModel ParseQuiptCatalogXml(XElement root, List<XElement> attributes)
    {
        // Category metadata from Category element; attributes from Code/Name pairs.
        var categoryId = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Category")?.Element(root.Name.Namespace + "Id")?.Value ?? "default";
        var categoryName = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Category")?.Element(root.Name.Namespace + "Name")?.Value;

        var attrModels = new List<AttributeModel>();
        foreach (var a in attributes)
        {
            var ns = a.Name.Namespace;
            var code = a.Element(ns + "Code")?.Value ?? a.Attribute("Code")?.Value ?? a.Attribute("name")?.Value;
            var name = a.Element(ns + "Name")?.Value ?? a.Attribute("Name")?.Value;
            if (string.IsNullOrEmpty(code)) continue;

            attrModels.Add(new AttributeModel
            {
                Key = NormalizeKey(code),
                DisplayName = name ?? code,
                DataType = AttributeDataType.String,
                Required = false,
                // Store both Code and Name for XPath lookup: Quipt uses Code
                // SourceXPath pattern: //Catalog/Attributes/Attribute[Code='XXX']/Value/a:string
            });
        }

        return new CategoryModel { Id = categoryId, Name = categoryName ?? categoryId, Attributes = attrModels };
    }

    private static CategoryModel ParseGenericSpecXml(XElement root, List<XElement> attributes)
    {
        // Category id/name from category element; map each Attribute subtree to AttributeModel.
        var categoryEl = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Category" || e.Name.LocalName == "category");
        var id = categoryEl?.Attribute("id")?.Value ?? categoryEl?.Element(categoryEl.Name.Namespace + "Id")?.Value ?? "default";
        var name = categoryEl?.Attribute("name")?.Value ?? categoryEl?.Element(categoryEl.Name.Namespace + "Name")?.Value ?? id;

        var attrModels = attributes.Select(a =>
        {
            var ns = a.Name.Namespace;
            var key = a.Attribute("key")?.Value ?? a.Attribute("name")?.Value ?? a.Element(ns + "Key")?.Value ?? a.Element(ns + "Code")?.Value ?? a.Value?.Trim();
            if (string.IsNullOrEmpty(key)) return null;
            return new AttributeModel
            {
                Key = NormalizeKey(key),
                DisplayName = a.Attribute("displayName")?.Value ?? a.Element(ns + "DisplayName")?.Value ?? key,
                DataType = AttributeDataType.String,
                Required = a.Attribute("required")?.Value == "true"
            };
        }).Where(x => x != null).Cast<AttributeModel>().ToList();

        return new CategoryModel { Id = id, Name = name ?? id, Attributes = attrModels };
    }

    private static CategoryModel InferFromXml(XElement root)
    {
        // Pull nodes whose parent is named like an attribute container.
        var attrs = root.Descendants()
            .Where(e => e.Parent?.Name.LocalName is "Attributes" or "attributes" or "AttributeList")
            .Select(e =>
            {
                var code = e.Attribute("Code")?.Value ?? e.Attribute("code")?.Value ?? e.Element(e.Name.Namespace + "Code")?.Value ?? e.Name.LocalName;
                return string.IsNullOrEmpty(code) ? null : new AttributeModel { Key = NormalizeKey(code), DisplayName = code };
            })
            .Where(x => x != null)
            .Cast<AttributeModel>()
            .ToList();

        return new CategoryModel { Id = "inferred", Name = "Inferred", Attributes = attrs };
    }

    // Trim user-facing keys so mapping compares stable tokens.
    private static string NormalizeKey(string key) => key?.Trim() ?? "";

    private static AttributeDataType ParseDataType(string? s)
    {
        // Map loose string labels from specs onto the canonical enum.
        return (s?.ToLowerInvariant()) switch
        {
            "number" or "numeric" or "integer" or "float" => AttributeDataType.Number,
            "bool" or "boolean" => AttributeDataType.Bool,
            "date" or "datetime" => AttributeDataType.Date,
            _ => AttributeDataType.String
        };
    }
}
