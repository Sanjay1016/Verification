using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Normalization;

namespace QuiptMapping.Inference.Compatibility;

// Applies datatype and enum-set rules on top of NormalizationPipeline canonical values.

/// <summary>
/// Schema-aware compatibility checks: DataType, Enum, Required.
/// </summary>
public class CompatibilityChecker
{
    private readonly NormalizationPipeline _pipeline;

    public CompatibilityChecker(NormalizationPipeline pipeline)
    {
        _pipeline = pipeline;
    }

    /// <summary>
    /// Returns a multiplier for type compatibility: 1.0 = neutral, &gt;1 = boost, &lt;1 = penalize.
    /// </summary>
    public double GetDataTypeMultiplier(AttributeDataType source, AttributeDataType target)
    {
        // Mirror TypeCompatibility-style ladder: exact boost, string flexibility, harsh bool/number mismatch.
        if (source == target) return 1.1;

        if (source == AttributeDataType.String && target == AttributeDataType.String) return 1.0;
        if (source == AttributeDataType.Number && target == AttributeDataType.Number) return 1.0;

        if (source == AttributeDataType.String && target != AttributeDataType.String) return 0.95;
        if (source != AttributeDataType.String && target == AttributeDataType.String) return 0.95;

        if ((source == AttributeDataType.Number && target == AttributeDataType.Bool) ||
            (source == AttributeDataType.Bool && target == AttributeDataType.Number))
            return 0.7;

        if (source == AttributeDataType.Date || target == AttributeDataType.Date)
            if (source != target) return 0.6;

        return 0.9;
    }

    /// <summary>
    /// Checks enum compatibility. Returns (multiplier, needsReview).
    /// Boost if both have enums with overlap; flag needsReview if target has enum but source doesn't.
    /// </summary>
    public (double Multiplier, bool NeedsReview) GetEnumCompatibility(AttributeModel source, AttributeModel target)
    {
        var srcEnums = source.EnumValues ?? Array.Empty<string>();
        var tgtEnums = target.EnumValues ?? Array.Empty<string>();

        // No target enum → neutral multiplier.
        if (tgtEnums.Count == 0)
            return (1.0, false); // target has no enum, no special handling

        if (srcEnums.Count == 0)
        {
            // Open-ended source onto closed target set — allow but force human review.
            return (0.9, true);
        }

        // Both have enums - check overlap (normalized)
        var srcSet = srcEnums.Select(e => _pipeline.Normalize(e)).ToHashSet();
        var tgtSet = tgtEnums.Select(e => _pipeline.Normalize(e)).ToHashSet();
        var overlap = srcSet.Intersect(tgtSet).Count();
        var union = srcSet.Union(tgtSet).Count();
        var jaccard = union == 0 ? 1.0 : (double)overlap / union;

        // Strong overlap boosts; partial overlap nudges; disjoint sets penalize and review.
        if (jaccard >= 0.3)
            return (1.1, false); // good overlap
        if (overlap > 0)
            return (1.05, false); // some overlap
        return (0.85, true); // no overlap - might need value mapping
    }

    /// <summary>
    /// Builds a compatibility rationale string.
    /// </summary>
    public string BuildCompatibilityRationale(
        AttributeModel source,
        AttributeModel target,
        double typeMult,
        (double Multiplier, bool NeedsReview) enumResult)
    {
        var parts = new List<string>();
        parts.Add($"type={GetTypeLabel(typeMult)}");
        if (enumResult.Multiplier != 1.0)
            parts.Add($"enum_mult={enumResult.Multiplier:F2}");
        if (enumResult.NeedsReview)
            parts.Add("enum_needs_review");
        return string.Join("; ", parts);
    }

    private static string GetTypeLabel(double mult)
    {
        if (mult >= 1.05) return "compatible";
        if (mult >= 0.95) return "compatible";
        if (mult >= 0.8) return "partial";
        return "incompatible";
    }
}
