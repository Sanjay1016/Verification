namespace QuiptMapping.Domain.Models;

// DTO: one proposed source→target attribute link with score and explainability fields.

/// <summary>
/// A suggested mapping from a source attribute to a target attribute.
/// </summary>
public class MappingCandidate
{
    /// <summary>
    /// Key of the source attribute (from Quipt spec).
    /// </summary>
    public required string SourceKey { get; init; }

    /// <summary>
    /// Key of the target attribute (from channel spec).
    /// </summary>
    public required string TargetKey { get; init; }

    /// <summary>
    /// Similarity score between 0 and 1.
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    /// Human-readable explanation (e.g., "exact match", "token overlap 0.85").
    /// </summary>
    public string? Rationale { get; init; }

    /// <summary>
    /// Optional XPath expression for extracting the value from source XML.
    /// </summary>
    public string? SourceXPath { get; init; }

    /// <summary>
    /// Whether this mapping needs manual review.
    /// </summary>
    public bool NeedsReview { get; init; }

    /// <summary>
    /// Optional diagnostics: score components, synonym hits, etc. for explainability.
    /// </summary>
    public IReadOnlyDictionary<string, object>? Diagnostics { get; init; }
}
