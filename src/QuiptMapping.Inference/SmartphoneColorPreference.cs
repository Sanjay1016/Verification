using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Diagnostics;
using QuiptMapping.Inference.XPath;

namespace QuiptMapping.Inference;

// Smartphone-only disambiguation when both EXACTCOLOR and GENERICCOLOR compete for channel Color.

/// <summary>
/// For smartphone → channel <c>Color</c>, chooses a single primary Quipt color field when both
/// <c>EXACTCOLOR</c> and <c>GENERICCOLOR</c> exist: prefer sample-backed EXACTCOLOR, else sample-backed GENERICCOLOR,
/// else default to <c>EXACTCOLOR</c> as primary (exclude <c>GENERICCOLOR</c> from competing for that target).
/// </summary>
internal static class SmartphoneColorPreference
{
    public static string? ResolveExcludedSourceKeyForColorTarget(
        CategoryModel source,
        AttributeModel targetAttr,
        string? sampleCatalogXml,
        MatchScoringContext ctx,
        XPathResolver xpathResolver)
    {
        // Only applies to channel "Color" on smartphone categories with both Quipt color codes present.
        if (!string.Equals(targetAttr.Key, "Color", StringComparison.OrdinalIgnoreCase))
            return null;

        if (!string.Equals(
                MappingWarningBuilder.MapQuiptSpecIdToCategoryKey(ctx.SourceCategory?.Id),
                "smartphones",
                StringComparison.OrdinalIgnoreCase))
            return null;

        var keys = source.Attributes.Select(a => a.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var hasExact = keys.Contains("EXACTCOLOR");
        var hasGeneric = keys.Contains("GENERICCOLOR");
        if (!hasExact || !hasGeneric)
            return null;

        // Sample-backed XPath proves which field is populated; tie-break prefers EXACTCOLOR for listings.
        var rExact = xpathResolver.Resolve("EXACTCOLOR", sampleCatalogXml);
        var rGen = xpathResolver.Resolve("GENERICCOLOR", sampleCatalogXml);

        // Both codes exist in spec: map Color from exactly one primary field.
        if (rExact.SampleValueNonEmpty && !rGen.SampleValueNonEmpty)
            return "GENERICCOLOR";
        if (rGen.SampleValueNonEmpty && !rExact.SampleValueNonEmpty)
            return "EXACTCOLOR";
        // Both have values, or neither has a non-empty sample: EXACTCOLOR is primary for listings.
        return "GENERICCOLOR";
    }
}
