namespace QuiptMapping.Domain.Models;

// DTO: outcome of compiling and optionally running a transform against sample XML.

/// <summary>
/// Result of XSLT validation.
/// </summary>
public class ValidationReport
{
    /// <summary>
    /// Whether the XSLT compiled successfully.
    /// </summary>
    public bool XsltCompiles { get; init; }

    /// <summary>
    /// Whether the transform succeeded against sample XML (when provided).
    /// </summary>
    public bool TransformSucceeded { get; init; }

    /// <summary>
    /// Any errors encountered during validation.
    /// </summary>
    public required IReadOnlyList<string> Errors { get; init; }
}
