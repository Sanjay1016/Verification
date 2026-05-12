namespace QuiptMapping.Api.Models;

// Successful mapping response DTOs mirroring domain MappingResult + validation + inference metadata.

/// <summary>
/// Response for POST /api/mapping/generate
/// </summary>
public class GenerateMappingResponse
{
    /// <summary>
    /// The mapping result (selected, unmapped sources, unmapped required targets).
    /// </summary>
    public MappingResultDto Mappings { get; set; } = new();

    /// <summary>
    /// Generated XSLT 1.0 stylesheet.
    /// </summary>
    public string Xslt { get; set; } = string.Empty;

    /// <summary>
    /// Validation report.
    /// </summary>
    public ValidationReportDto Validation { get; set; } = new();

    /// <summary>
    /// Non-fatal warnings (category/XML consistency, fallback XPath usage, low confidence counts).
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// Metadata about inferred channel spec/template usage.
    /// </summary>
    public InferenceMetadataDto Inference { get; set; } = new();
}

public class MappingResultDto
{
    public List<MappingCandidateDto> Selected { get; set; } = new();
    public List<string> UnmappedSource { get; set; } = new();
    public List<string> UnmappedRequiredTarget { get; set; } = new();
}

public class MappingCandidateDto
{
    public string SourceKey { get; set; } = string.Empty;
    public string TargetKey { get; set; } = string.Empty;
    public double Score { get; set; }
    public string? Rationale { get; set; }
    public string? SourceXPath { get; set; }
    public bool NeedsReview { get; set; }
    public IReadOnlyDictionary<string, object>? Diagnostics { get; set; }
}

public class ValidationReportDto
{
    public bool XsltCompiles { get; set; }
    public bool TransformSucceeded { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class InferenceMetadataDto
{
    public bool InferredChannelSpec { get; set; }
    public string? Strategy { get; set; }
    public string? CatalogProfileKey { get; set; }
    public string? Confidence { get; set; }
}
