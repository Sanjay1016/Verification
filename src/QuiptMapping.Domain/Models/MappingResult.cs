namespace QuiptMapping.Domain.Models;

// DTO: chosen mappings plus source/target gaps after running the mapping engine.

/// <summary>
/// Result of the attribute mapping inference.
/// </summary>
public class MappingResult
{
    /// <summary>
    /// Selected mappings (one per target attribute when score > threshold).
    /// </summary>
    public required IReadOnlyList<MappingCandidate> Selected { get; init; }

    /// <summary>
    /// Source attributes that were not mapped to any target.
    /// </summary>
    public required IReadOnlyList<string> UnmappedSource { get; init; }

    /// <summary>
    /// Required target attributes that have no mapping (or low-confidence mapping).
    /// </summary>
    public required IReadOnlyList<string> UnmappedRequiredTarget { get; init; }
}
