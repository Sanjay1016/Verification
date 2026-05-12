using QuiptMapping.Domain.Models;

namespace QuiptMapping.Inference.Diagnostics;

// Heuristic warnings: category sniffing from XML, profile expectation drift, mapping confidence.

/// <summary>
/// Builds non-fatal warnings for mapping/XSLT generation (category consistency, XPath fallbacks, confidence).
/// </summary>
public static class MappingWarningBuilder
{
    /// <summary>
    /// Infers Quipt product family from raw sample catalog XML using characteristic attribute codes.
    /// </summary>
    public static string? InferSampleQuiptCategoryKey(string? sampleCatalogXml)
    {
        // Scan for hallmark attribute codes that indicate laptop/phone/desktop payloads.
        if (string.IsNullOrWhiteSpace(sampleCatalogXml)) return null;
        var u = sampleCatalogXml.ToUpperInvariant();
        if (u.Contains(">NOTEBOOKFORMFACT<") || u.Contains(">NOTEBOOKPRODLINE<") || u.Contains(">LAPTOPOS<") || u.Contains(">LAPTOPPRODLINE<"))
            return "laptops";
        if (u.Contains(">PHONEMODEL<") || u.Contains(">SIMTYPE<") || u.Contains(">SIMLOCK<") || u.Contains(">IMEI<")
            || u.Contains(">CELLULARNETWORK<") || u.Contains(">NETWORKPROVIDER<") || u.Contains(">DUALSIM<")
            || u.Contains(">WIRELESSTECH<") || u.Contains(">REARCAM<"))
            return "smartphones";
        if (u.Contains(">DESKTOPOS<") || u.Contains(">DESKTOPFORMFACT<") || u.Contains(">DESKTOPPRODLINE<"))
            return "desktops";
        return null;
    }

    public static string? MapQuiptSpecIdToCategoryKey(string? quiptSpecId)
    {
        // Normalize slugs from API/catalog profiles into synonym bucket keys.
        if (string.IsNullOrWhiteSpace(quiptSpecId)) return null;
        var s = quiptSpecId.Trim().ToLowerInvariant();
        if (s is "desktop-pcs" or "desktops") return "desktops";
        if (s is "laptop-pcs" or "laptops" or "notebook-pcs") return "laptops";
        if (s is "smartphones" or "cellular-phones" or "cell-phones") return "smartphones";
        return null;
    }

    public static IReadOnlyList<string> Build(
        CategoryModel source,
        CategoryModel target,
        string? sampleCatalogXml,
        MappingResult mappings,
        string? expectedSourceCategoryKey,
        string? expectedChannelId,
        IReadOnlyList<string>? profileNotes)
    {
        // Accumulate profile notes, XPath fragility hints, and confidence summaries.
        var warnings = new List<string>();

        if (profileNotes is { Count: > 0 })
            warnings.AddRange(profileNotes);

        if (string.IsNullOrWhiteSpace(sampleCatalogXml))
            warnings.Add("No sampleCatalogXml: XPath resolution uses default patterns; transform validation may be weaker.");
        else
        {
            // Cross-check sniffed XML family vs declared Quipt spec id and optional profile expectation.
            var sniffed = InferSampleQuiptCategoryKey(sampleCatalogXml);
            var fromSpec = MapQuiptSpecIdToCategoryKey(source.Id);
            if (sniffed != null && fromSpec != null && !string.Equals(sniffed, fromSpec, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(
                    $"Possible Quipt category mismatch: quiptSpec.id maps to '{fromSpec}' but sample XML suggests '{sniffed}' (heuristic from attribute codes).");
            }

            if (!string.IsNullOrWhiteSpace(expectedSourceCategoryKey)
                && sniffed != null
                && !string.Equals(sniffed, expectedSourceCategoryKey.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(
                    $"Catalog profile expected source category '{expectedSourceCategoryKey}' but sample XML heuristic suggests '{sniffed}'.");
            }
        }

        if (!string.IsNullOrWhiteSpace(expectedChannelId)
            && !string.IsNullOrWhiteSpace(target.Id)
            && !string.Equals(expectedChannelId.Trim(), target.Id.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add(
                $"Channel id mismatch: channelSpec.id is '{target.Id}' but catalog profile expected '{expectedChannelId}'.");
        }

        // Count XPath fallbacks and sub-threshold scores across selected mappings.
        var fallbackXpath = 0;
        var lowConfidence = 0;
        foreach (var m in mappings.Selected)
        {
            if (m.Diagnostics != null
                && m.Diagnostics.TryGetValue("xpath_warning", out var w)
                && w is string ws
                && !string.IsNullOrEmpty(ws))
            {
                fallbackXpath++;
            }

            if (m.Score < 0.75) lowConfidence++;
        }

        if (fallbackXpath > 0)
            warnings.Add($"{fallbackXpath} mapping(s) use fallback XPath (attribute node not found or empty in sample XML).");

        if (lowConfidence > 0)
            warnings.Add($"{lowConfidence} mapping(s) scored below 0.75 (review recommended).");

        return warnings;
    }
}
