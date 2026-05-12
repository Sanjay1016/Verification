using System.Text.Json;

namespace QuiptMapping.ChannelInventoryDemo;

/// <summary>
/// Builds a small channel spec JSON from a flat listing so the normal channel reader can load it.
/// </summary>
public static class ListingChannelSpecBuilder
{
    public static JsonElement ToChannelSpecElement(JsonElement listing)
    {
        // One row per simple field on the listing (skip nested objects/arrays).
        var attrs = new List<Dictionary<string, object?>>();
        foreach (var prop in listing.EnumerateObject())
        {
            if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                continue;

            var dt = prop.Value.ValueKind switch
            {
                JsonValueKind.Number => "number",
                JsonValueKind.True or JsonValueKind.False => "boolean",
                _ => "string"
            };

            attrs.Add(new Dictionary<string, object?>
            {
                ["key"] = prop.Name,
                ["displayName"] = prop.Name,
                ["dataType"] = dt,
                ["required"] = false
            });
        }

        // Wrap the list in id/name/attributes like other channel specs in the app.
        var root = new Dictionary<string, object?>
        {
            ["id"] = "channel_listing_instance",
            ["name"] = "Channel listing (inferred spec)",
            ["attributes"] = attrs
        };

        // Serialize with normal property names so the reader sees a steady layout.
        return JsonSerializer.SerializeToElement(root);
    }
}
