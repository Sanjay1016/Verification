using System.Text.Json;

namespace QuiptMapping.ChannelInventoryDemo;

/// <summary>
/// Fake listing JSON for the screen only. Real buys go through <c>InferenceBackedSkuResolver</c> and the same matcher as the API.
/// </summary>
public sealed class CanonicalSpecMapper
{
    private static readonly JsonSerializerOptions JsonWrite = new() { WriteIndented = false };

    public JsonElement GetListingForDisplay(string platform, string sku)
    {
        // Each shop (alpha/beta) shows different JSON names for the same product SKU.
        var p = NormalizePlatform(platform);
        object payload = (p, sku.ToUpperInvariant()) switch
        {
            ("alpha", "IPHONE17PRO-256-TIT") => new
            {
                channel = "aurora",
                product_line = "Apple iPhone 17 Pro",
                memory_gb = 256,
                finish_code = "TITANIUM_NATURAL",
                region = "US-Unlocked"
            },
            ("alpha", "IPHONE17PRO-512-BLK") => new
            {
                channel = "aurora",
                product_line = "Apple iPhone 17 Pro",
                memory_gb = 512,
                finish_code = "BLACK_TITANIUM",
                region = "US-Unlocked"
            },
            ("alpha", "ACCESS-USBC-2M") => new
            {
                channel = "aurora",
                product_family = "Accessories",
                sku_vendor = "CBL-USBC-2M-BRD",
                length_meters = 2.0,
                material = "braided_nylon"
            },
            ("beta", "IPHONE17PRO-256-TIT") => new
            {
                ChannelId = "Nimbus",
                ModelName = "Apple iPhone 17 Pro",
                StorageGB = "256",
                CaseMaterial = "Natural Titanium",
                WarrantyMonths = 12
            },
            ("beta", "IPHONE17PRO-512-BLK") => new
            {
                ChannelId = "Nimbus",
                ModelName = "Apple iPhone 17 Pro",
                StorageGB = "512",
                CaseMaterial = "Black Titanium",
                WarrantyMonths = 12
            },
            ("beta", "ACCESS-USBC-2M") => new
            {
                ChannelId = "Nimbus",
                MerchClass = "Cable",
                Connector = "USB-C to USB-C",
                LengthM = 2,
                RetailHandle = "R-CBL-2M-01"
            },
            _ => new { error = "unknown sku for demo listings", sku, platform = p }
        };

        return JsonSerializer.SerializeToElement(payload, JsonWrite);
    }

    // Normalize "Alpha" / "ALPHA" to alpha or beta for the switch above.
    private static string NormalizePlatform(string platform) =>
        platform.Trim().ToLowerInvariant();
}
