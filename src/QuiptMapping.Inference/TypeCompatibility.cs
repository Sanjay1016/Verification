using QuiptMapping.Domain.Models;

namespace QuiptMapping.Inference;

// Legacy static multipliers for coarse AttributeDataType compatibility (superseded in places by CompatibilityChecker).

/// <summary>
/// Checks type compatibility between source and target attributes.
/// Boosts score if compatible, penalizes if incompatible.
/// </summary>
public static class TypeCompatibility
{
    /// <summary>
    /// Returns a multiplier: 1.0 = neutral, >1 = boost, <1 = penalize.
    /// </summary>
    public static double GetCompatibilityMultiplier(AttributeDataType source, AttributeDataType target)
    {
        // Exact type match gets a small boost; mismatches follow coarse penalty table.
        if (source == target) return 1.1; // boost for exact match

        // Compatible pairs
        if ((source == AttributeDataType.Number && target == AttributeDataType.Number) ||
            (source == AttributeDataType.String && target == AttributeDataType.String))
            return 1.0;

        // String can often hold number, bool, date
        if (source == AttributeDataType.String && target != AttributeDataType.String)
            return 0.95; // slight penalty
        if (source != AttributeDataType.String && target == AttributeDataType.String)
            return 0.95;

        // Number <-> Bool: usually incompatible
        if ((source == AttributeDataType.Number && target == AttributeDataType.Bool) ||
            (source == AttributeDataType.Bool && target == AttributeDataType.Number))
            return 0.7;

        // Date with non-date
        if (source == AttributeDataType.Date || target == AttributeDataType.Date)
            if (source != target) return 0.6;

        // Unclassified mismatch: small generic penalty.
        return 0.9; // default slight penalty
    }
}
