using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;

namespace QuiptMapping.Adapters;

// Parses marketplace/channel specs (eBay, Amazon-style, generic) into CategoryModel.

/// <summary>
/// Parses channel (eBay/Amazon) spec JSON/XML into canonical CategoryModel.
/// Uses same parsing logic as QuiptSpecAdapter but handles channel-specific schemas.
/// </summary>
public class ChannelSpecAdapter : ISpecAdapter
{
    private readonly ILogger<ChannelSpecAdapter> _logger;

    public ChannelSpecAdapter(ILogger<ChannelSpecAdapter> logger)
    {
        _logger = logger;
    }

    public CategoryModel ParseJson(string json)
    {
        // Parse root JSON: prefer eBay itemAspects, then Amazon-like/generic attributes, else infer.
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // eBay-style taxonomy: localized aspect names and optional value lists.
            if (root.TryGetProperty("itemAspects", out var aspects))
            {
                return ParseEbayTaxonomyJson(root);
            }

            // Amazon-style or mixed JSON: productTypes and/or attributes container.
            if (root.TryGetProperty("attributes", out _) || root.TryGetProperty("productTypes", out _))
            {
                return ParseGenericChannelJson(root);
            }

            // Plain { id, name, attributes: [...] } blob.
            if (root.TryGetProperty("attributes", out var attrsEl))
            {
                return ParseGenericSpecJson(root);
            }

            return InferFromJson(root);
        }
        // Invalid JSON: log and surface as argument exception.
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Channel spec JSON parse failed");
            throw new ArgumentException($"Invalid JSON: {ex.Message}", ex);
        }
    }

    public CategoryModel ParseXml(string xml)
    {
        // Load XML and map Attribute/itemAspect descendants when present.
        try
        {
            var doc = XDocument.Parse(xml);
            var root = doc.Root ?? throw new ArgumentException("Empty XML document");

            var attributes = root.Descendants()
                .Where(e => e.Name.LocalName is "Attribute" or "attribute" or "itemAspect")
                .ToList();

            if (attributes.Count > 0)
            {
                return ParseGenericSpecXml(root, attributes);
            }

            return InferFromXml(root);
        }
        // Unexpected load errors: log and wrap (preserve explicit ArgumentException from guard).
        catch (Exception ex) when (ex is not ArgumentException)
        {
            _logger.LogWarning(ex, "Channel spec XML parse failed");
            throw new ArgumentException($"Invalid XML: {ex.Message}", ex);
        }
    }

    private static CategoryModel ParseEbayTaxonomyJson(JsonElement root)
    {
        // Flatten itemAspects into attributes; carry enum values when aspectValues exist.
        var categoryId = root.TryGetProperty("categoryId", out var c) ? c.GetString() ?? "unknown" : "unknown";
        var attrs = new List<AttributeModel>();

        foreach (var a in root.GetProperty("itemAspects").EnumerateArray())
        {
            var name = a.TryGetProperty("localizedAspectName", out var ln) ? ln.GetString()
                : a.TryGetProperty("aspectName", out var an) ? an.GetString()
                : a.TryGetProperty("name", out var n) ? n.GetString()
                : null;
            if (string.IsNullOrEmpty(name)) continue;

            var key = NormalizeKey(name);
            attrs.Add(new AttributeModel
            {
                Key = key,
                DisplayName = name,
                DataType = AttributeDataType.String,
                Required = a.TryGetProperty("required", out var r) && r.GetBoolean(),
                EnumValues = a.TryGetProperty("aspectValues", out var av)
                    ? av.EnumerateArray().Select(x => x.TryGetProperty("localizedValue", out var lv) ? lv.GetString() : x.GetString()).Where(x => x != null).Cast<string>().ToList()
                    : null
            });
        }

        return new CategoryModel { Id = categoryId, Name = categoryId, Attributes = attrs };
    }

    private static CategoryModel ParseGenericChannelJson(JsonElement root)
    {
        // Resolve category id/name, then read attributes from attributes or itemAspects array.
        var id = root.TryGetProperty("categoryId", out var ci) ? ci.GetString()
            : root.TryGetProperty("id", out var i) ? i.GetString()
            : "default";
        var name = root.TryGetProperty("categoryName", out var cn) ? cn.GetString()
            : root.TryGetProperty("name", out var n) ? n.GetString()
            : id;

        var attrs = new List<AttributeModel>();
        JsonElement? attrsEl = null;
        if (root.TryGetProperty("attributes", out var a1)) attrsEl = a1;
        else if (root.TryGetProperty("itemAspects", out var a2)) attrsEl = a2;

        if (attrsEl.HasValue)
        {
            // Normalize keys from whichever field the channel used (key/name/localized name).
            foreach (var a in attrsEl.Value.EnumerateArray())
            {
                var key = a.TryGetProperty("key", out var k) ? k.GetString()
                    : a.TryGetProperty("name", out var n2) ? n2.GetString()
                    : a.TryGetProperty("localizedAspectName", out var ln) ? ln.GetString()
                    : null;
                if (string.IsNullOrEmpty(key)) continue;

                attrs.Add(new AttributeModel
                {
                    Key = NormalizeKey(key),
                    DisplayName = a.TryGetProperty("displayName", out var dn) ? dn.GetString() : key,
                    DataType = ParseDataType(a.TryGetProperty("dataType", out var dt) ? dt.GetString() : null),
                    Required = a.TryGetProperty("required", out var r) && r.GetBoolean()
                });
            }
        }

        return new CategoryModel { Id = id ?? "default", Name = name ?? id ?? "default", Attributes = attrs };
    }

    private static CategoryModel ParseGenericSpecJson(JsonElement root)
    {
        // Simple id/name + attributes array with optional metadata fields.
        var id = root.TryGetProperty("id", out var i) ? i.GetString() ?? "default" : "default";
        var name = root.TryGetProperty("name", out var n) ? n.GetString() : id;
        var attrs = new List<AttributeModel>();

        foreach (var a in root.GetProperty("attributes").EnumerateArray())
        {
            var key = a.TryGetProperty("key", out var k) ? k.GetString()
                : a.TryGetProperty("name", out var n2) ? n2.GetString()
                : null;
            if (string.IsNullOrEmpty(key)) continue;

            attrs.Add(new AttributeModel
            {
                Key = NormalizeKey(key),
                DisplayName = a.TryGetProperty("displayName", out var dn) ? dn.GetString() : key,
                DataType = ParseDataType(a.TryGetProperty("dataType", out var dt) ? dt.GetString() : null),
                Required = a.TryGetProperty("required", out var r) && r.GetBoolean(),
                Unit = a.TryGetProperty("unit", out var u) ? u.GetString() : null
            });
        }

        return new CategoryModel { Id = id, Name = name ?? id, Attributes = attrs };
    }

    private static CategoryModel InferFromJson(JsonElement root)
    {
        // Same heuristic as Quipt adapter: first "attributes" array wins.
        var attrs = new List<AttributeModel>();
        foreach (var prop in root.EnumerateObject())
        {
            if (prop.Name.Equals("attributes", StringComparison.OrdinalIgnoreCase) && prop.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in prop.Value.EnumerateArray())
                {
                    var key = a.TryGetProperty("key", out var k) ? k.GetString() : a.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (!string.IsNullOrEmpty(key))
                        attrs.Add(new AttributeModel { Key = NormalizeKey(key), DisplayName = key });
                }
                break;
            }
        }
        return new CategoryModel { Id = "inferred", Name = "Inferred", Attributes = attrs };
    }

    private static CategoryModel ParseGenericSpecXml(XElement root, List<XElement> attributes)
    {
        // Category wrapper optional; project XML nodes into AttributeModel rows.
        var categoryEl = root.Descendants().FirstOrDefault(e => e.Name.LocalName is "Category" or "category");
        var id = categoryEl?.Attribute("id")?.Value ?? "default";
        var name = categoryEl?.Attribute("name")?.Value ?? id;

        var attrModels = attributes.Select(a =>
        {
            var ns = a.Name.Namespace;
            var key = a.Attribute("key")?.Value ?? a.Attribute("name")?.Value ?? a.Element(ns + "Key")?.Value ?? a.Element(ns + "Name")?.Value ?? a.Name.LocalName;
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
        // Simpler XML heuristic: children under Attributes parents become attributes.
        var attrs = root.Descendants()
            .Where(e => e.Parent?.Name.LocalName is "Attributes" or "attributes")
            .Select(e =>
            {
                var code = e.Attribute("name")?.Value ?? e.Attribute("key")?.Value ?? e.Name.LocalName;
                return new AttributeModel { Key = NormalizeKey(code), DisplayName = code };
            })
            .ToList();

        return new CategoryModel { Id = "inferred", Name = "Inferred", Attributes = attrs };
    }

    // Normalize channel keys: trim and replace spaces/dashes with underscores for stable joins.
    private static string NormalizeKey(string key) => key?.Trim().Replace(" ", "_").Replace("-", "_") ?? "";

    private static AttributeDataType ParseDataType(string? s)
    {
        // Loose string labels from channel specs → canonical AttributeDataType.
        return (s?.ToLowerInvariant()) switch
        {
            "number" or "numeric" or "integer" or "float" => AttributeDataType.Number,
            "bool" or "boolean" => AttributeDataType.Bool,
            "date" or "datetime" => AttributeDataType.Date,
            _ => AttributeDataType.String
        };
    }
}
