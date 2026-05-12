using System.Text.Json;

namespace QuiptMapping.ChannelInventoryDemo;

/// <summary>
/// Tiny Quipt-side spec used as the "from" side when matching a shop listing to hub fields.
/// Display names include words shops often use (storage, color, cable length) so matching scores better.
/// </summary>
public static class HubQuiptCanonicalSpec
{
    /// <summary>JSON in the shape QuiptSpecAdapter expects: id, name, and a list of attributes.</summary>
    /// <remarks>Extra words in displayName help the matcher line up different shop field names.</remarks>
    public static JsonElement JsonElement { get; } = JsonSerializer.SerializeToElement(new
    {
        id = "quipt_hub_canonical",
        name = "Quipt hub — canonical sellable attributes",
        attributes = new object[]
        {
            new { key = "storage_capacity_gb", displayName = "Storage capacity GB StorageGB memory_gb", dataType = "number", required = false },
            new { key = "device_finish", displayName = "Device finish case material CaseMaterial finish_code", dataType = "string", required = false },
            new { key = "cable_length_meters", displayName = "Cable length meters LengthM length_meters", dataType = "number", required = false },
            new { key = "merch_class", displayName = "Merchandise class MerchClass product_family", dataType = "string", required = false }
        }
    });
}
