using System.Text.Json;
using System.Text.Json.Serialization;
using QuiptMapping.Api.Models;

namespace QuiptMapping.Api.Serialization;

// Custom JsonConverter: tolerate shorthand root objects that embed quipt attributes without wrapper.

/// <summary>
/// Accepts the normal envelope plus shorthand: a bare Quipt category object
/// <c>{ "id", "name", "attributes" }</c> at the root (with optional <c>channelSpec</c> sibling).
/// </summary>
public sealed class GenerateMappingRequestJsonConverter : JsonConverter<GenerateMappingRequest>
{
    public override GenerateMappingRequest Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // Parse once to JsonDocument so we can optionally synthesize quiptSpec from shorthand roots.
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return new GenerateMappingRequest();

        var req = new GenerateMappingRequest();

        if (TryString(root, "catalogProfileKey", out var cpk))
            req.CatalogProfileKey = cpk;
        if (TryString(root, "quiptSpecXml", out var qxml))
            req.QuiptSpecXml = qxml;
        if (TryString(root, "channelSpecXml", out var cxml))
            req.ChannelSpecXml = cxml;
        if (TryString(root, "sampleCatalogXml", out var sc))
            req.SampleCatalogXml = sc;
        if (TryString(root, "expectedSourceCategoryKey", out var exp))
            req.ExpectedSourceCategoryKey = exp;
        if (TryString(root, "expectedChannelId", out var ech))
            req.ExpectedChannelId = ech;
        if (TryString(root, "inferenceMode", out var mode))
            req.InferenceMode = mode;
        if (TryString(root, "marketplaceHint", out var mk))
            req.MarketplaceHint = mk;

        if (root.TryGetProperty("quiptSpec", out var qs) && qs.ValueKind == JsonValueKind.Object)
            req.QuiptSpec = qs.Clone();
        if (root.TryGetProperty("channelSpec", out var cs) && cs.ValueKind == JsonValueKind.Object)
            req.ChannelSpec = cs.Clone();

        // If callers POST { id, name, attributes } without quiptSpec, rebuild the object from those props.
        var needsQuipt = req.QuiptSpec == null
                         && string.IsNullOrWhiteSpace(req.QuiptSpecXml)
                         && string.IsNullOrWhiteSpace(req.CatalogProfileKey);
        if (needsQuipt
            && root.TryGetProperty("attributes", out var attrs)
            && attrs.ValueKind == JsonValueKind.Array)
            req.QuiptSpec = BuildQuiptCategoryElement(root);

        return req;
    }

    private static JsonElement BuildQuiptCategoryElement(JsonElement root)
    {
        // Stream a fresh object containing only id/name/attributes when present on the incoming root.
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            foreach (var name in new[] { "id", "name", "attributes" })
            {
                if (root.TryGetProperty(name, out var p))
                {
                    w.WritePropertyName(name);
                    p.WriteTo(w);
                }
            }

            w.WriteEndObject();
        }

        return JsonDocument.Parse(ms.ToArray()).RootElement.Clone();
    }

    private static bool TryString(JsonElement root, string name, out string? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String)
            return false;
        value = el.GetString();
        return !string.IsNullOrWhiteSpace(value);
    }

    public override void Write(Utf8JsonWriter writer, GenerateMappingRequest value, JsonSerializerOptions options)
    {
        // Round-trip only explicitly modeled fields (converter-owned shape).
        writer.WriteStartObject();
        if (value.CatalogProfileKey != null)
            writer.WriteString("catalogProfileKey", value.CatalogProfileKey);
        if (value.QuiptSpecXml != null)
            writer.WriteString("quiptSpecXml", value.QuiptSpecXml);
        if (value.ChannelSpecXml != null)
            writer.WriteString("channelSpecXml", value.ChannelSpecXml);
        if (value.SampleCatalogXml != null)
            writer.WriteString("sampleCatalogXml", value.SampleCatalogXml);
        if (value.ExpectedSourceCategoryKey != null)
            writer.WriteString("expectedSourceCategoryKey", value.ExpectedSourceCategoryKey);
        if (value.ExpectedChannelId != null)
            writer.WriteString("expectedChannelId", value.ExpectedChannelId);
        if (value.InferenceMode != null)
            writer.WriteString("inferenceMode", value.InferenceMode);
        if (value.MarketplaceHint != null)
            writer.WriteString("marketplaceHint", value.MarketplaceHint);
        if (value.QuiptSpec is { } q)
        {
            writer.WritePropertyName("quiptSpec");
            q.WriteTo(writer);
        }

        if (value.ChannelSpec is { } c)
        {
            writer.WritePropertyName("channelSpec");
            c.WriteTo(writer);
        }

        writer.WriteEndObject();
    }
}
