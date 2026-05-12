using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;

namespace QuiptMapping.ChannelInventoryDemo;

/// <summary>
/// Figures out the hub SKU from a shop listing: runs the same pipeline as <c>POST /api/Mapping/generate</c>,
/// copies listing values onto hub field names, then uses a small fixed lookup table for phones/cables.
/// </summary>
public sealed class InferenceBackedSkuResolver
{
    private readonly InventoryMappingPipeline _pipeline;
    private readonly ILogger<InferenceBackedSkuResolver> _logger;

    /// <summary>
    /// Score cutoffs for the matcher. If a pair is "needs review" and the score is under 0.5, it is dropped—so we try lower cutoffs when ML is on.
    /// </summary>
    private static readonly double[] ScoreThresholdRetries = [0.52, 0.40, 0.30, 0.22];

    public InferenceBackedSkuResolver(InventoryMappingPipeline pipeline, ILogger<InferenceBackedSkuResolver> logger)
    {
        _pipeline = pipeline;
        _logger = logger;
    }

    public bool TryResolveSku(string platform, JsonElement listing, out string sku, out string detail)
    {
        sku = "";
        detail = "";
        _ = platform;

        // Listing must be a simple JSON object (flat keys), not nested arrays/objects here.
        if (listing.ValueKind != JsonValueKind.Object)
        {
            detail = "listing must be a JSON object.";
            return false;
        }

        // Turn the listing into the JSON shape our channel reader expects.
        JsonElement channelSpec;
        try
        {
            channelSpec = ListingChannelSpecBuilder.ToChannelSpecElement(listing);
        }
        catch (Exception ex)
        {
            detail = $"Could not build channel spec from listing: {ex.Message}";
            return false;
        }

        MappingResult mappings = default!;
        IReadOnlyList<string> warnings = Array.Empty<string>();
        try
        {
            // Try again with a lower score bar so ML mode can still return pairs we can use.
            foreach (var thr in ScoreThresholdRetries)
            {
                (mappings, _, _, warnings) = _pipeline.Generate(
                    HubQuiptCanonicalSpec.JsonElement,
                    null,
                    channelSpec,
                    null,
                    null,
                    thr,
                    expectedSourceCategoryKey: null,
                    expectedChannelId: null,
                    profileNotes: null);

                var projectedTry = ProjectListingOntoQuiptKeys(listing, mappings.Selected);
                _logger.LogInformation(
                    "Inventory mapping: threshold={Threshold}, selectedPairs={Count}, projectedFields={Proj}",
                    thr, mappings.Selected.Count, projectedTry.Count);
                if (projectedTry.Count > 0)
                    break;
            }

            if (warnings.Count > 0)
                _logger.LogDebug("Mapping warnings: {Warnings}", string.Join("; ", warnings.Take(5)));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Mapping pipeline failed");
            detail = $"Mapping inference failed: {ex.Message}";
            return false;
        }

        // Copy values from the listing onto hub keys using the pairs the matcher picked.
        var projected = ProjectListingOntoQuiptKeys(listing, mappings.Selected);
        if (projected.Count == 0)
        {
            detail = mappings.Selected.Count == 0
                ? "Inference produced no attribute pairs (try QUIPTMAPPING_MODE=heuristic_only if ML scores block matches). Hub attributes: storage_capacity_gb, device_finish, cable_length_meters, merch_class."
                : "Inference returned pairs but listing keys did not match mapped channel field names (projection empty).";
            return false;
        }

        // Small hand-written rules: storage + finish → phone SKUs; merch/length → cable SKU.
        if (TrySkuFromProjectedAttributes(projected, out sku, out detail))
        {
            detail = "Resolved via IMappingEngine + hub projection: " + detail;
            return true;
        }

        return false;
    }

    /// <summary>
    /// For each matched pair, copy the listing value from the shop field name onto the hub field name.
    /// </summary>
    private static Dictionary<string, string> ProjectListingOntoQuiptKeys(JsonElement listing, IReadOnlyList<MappingCandidate> selected)
    {
        var projected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in selected)
        {
            if (string.IsNullOrWhiteSpace(m.SourceKey) || string.IsNullOrWhiteSpace(m.TargetKey))
                continue;
            if (!TryGetListingString(listing, m.TargetKey, out var raw))
                continue;
            projected[m.SourceKey] = raw;
        }

        return projected;
    }

    private static bool TryGetListingString(JsonElement listing, string targetKey, out string value)
    {
        value = "";
        var normTarget = NormalizeAttrKey(targetKey);
        foreach (var p in listing.EnumerateObject())
        {
            if (string.Equals(p.Name, targetKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(NormalizeAttrKey(p.Name), normTarget, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value.ValueKind switch
                {
                    JsonValueKind.String => p.Value.GetString() ?? "",
                    JsonValueKind.Number => p.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => p.Value.GetRawText()
                };
                return true;
            }
        }

        return false;
    }

    /// <summary>Clean field names the same way the channel adapter does (spaces/dashes to underscores).</summary>
    private static string NormalizeAttrKey(string key) =>
        key.Trim().Replace(" ", "_", StringComparison.Ordinal).Replace("-", "_", StringComparison.Ordinal);

    private static bool TrySkuFromProjectedAttributes(IReadOnlyDictionary<string, string> p, out string sku, out string detail)
    {
        sku = "";
        detail = "";

        p.TryGetValue("storage_capacity_gb", out var storageRaw);
        p.TryGetValue("device_finish", out var finishRaw);
        p.TryGetValue("cable_length_meters", out var cableLenRaw);
        p.TryGetValue("merch_class", out var merchRaw);

        // Turn text into numbers so we can spot phones vs cables with simple if checks.
        var storage = ParseIntLoose(storageRaw);
        var finish = (finishRaw ?? "").Trim();
        var merch = (merchRaw ?? "").Trim();
        var cableLen = ParseDoubleLoose(cableLenRaw);

        var looksPhone = storage is > 0 and < 1024
                         && (finish.Length > 0 || p.ContainsKey("device_finish"));

        if (looksPhone)
        {
            if (storage == 256 && finish.Contains("Titanium", StringComparison.OrdinalIgnoreCase)
                                && !finish.Contains("Black", StringComparison.OrdinalIgnoreCase))
            {
                sku = "IPHONE17PRO-256-TIT";
                detail = $"storage={storage}, finish matched 256 GB natural titanium.";
                return true;
            }

            if (storage == 512 && finish.Contains("Black", StringComparison.OrdinalIgnoreCase))
            {
                sku = "IPHONE17PRO-512-BLK";
                detail = $"storage={storage}, finish matched black titanium.";
                return true;
            }

            detail = $"Projected phone attributes (storage={storage}, finish='{finish}') did not match a known hub SKU.";
            return false;
        }

        var cableish = merch.Contains("Cable", StringComparison.OrdinalIgnoreCase)
                       || merch.Contains("Accessor", StringComparison.OrdinalIgnoreCase)
                       || (cableLen is > 1.5 and < 2.5 && storage == 0);

        if (cableish)
        {
            sku = "ACCESS-USBC-2M";
            detail = $"accessory projection (merch='{merch}', cable_length_m={cableLen?.ToString(CultureInfo.InvariantCulture) ?? "n/a"}).";
            return true;
        }

        detail = $"Could not map projected hub attributes to a SKU (storage={storage}, finish='{finish}', merch='{merch}').";
        return false;
    }

    private static int ParseIntLoose(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        return int.TryParse(s.Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
    }

    private static double? ParseDoubleLoose(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
    }
}
