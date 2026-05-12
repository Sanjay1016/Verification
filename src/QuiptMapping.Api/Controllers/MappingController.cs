using Microsoft.AspNetCore.Mvc;
using QuiptMapping.Adapters;
using QuiptMapping.Api.Models;
using QuiptMapping.Api.Services;

namespace QuiptMapping.Api.Controllers;

// HTTP endpoints that build field maps and XSLT from Quipt + shop specs (and optional catalog profiles).

[ApiController]
[Route("api/[controller]")]
public class MappingController : ControllerBase
{
    private readonly MappingService _mappingService;
    private readonly CatalogProfileRegistry _catalogProfiles;
    private readonly QuiptSpecAdapter _quiptAdapter;
    private readonly ILogger<MappingController> _logger;

    public MappingController(
        MappingService mappingService,
        CatalogProfileRegistry catalogProfiles,
        QuiptSpecAdapter quiptAdapter,
        ILogger<MappingController> logger)
    {
        _mappingService = mappingService;
        _catalogProfiles = catalogProfiles;
        _quiptAdapter = quiptAdapter;
        _logger = logger;
    }

    /// <summary>
    /// Generates attribute mappings and XSLT from Quipt + Channel specs.
    /// </summary>
    [HttpPost("generate")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(GenerateMappingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult Generate([FromBody] GenerateMappingRequest request)
    {
        try
        {
            // Fill in missing pieces from catalog profiles or "guess the channel" mode, then validate the request.
            var prep = PrepareGenerateRequest(request, out var profileNotes, out var inferenceUsed, out var inferredProfileKey, out var inferenceConfidence);
            if (prep != null)
                return prep;

            // Run parsers, matcher, XSLT build, and checks—same core as the inventory demo.
            var (mappings, xslt, validation, warnings) = _mappingService.Generate(
                request.QuiptSpec,
                request.QuiptSpecXml,
                request.ChannelSpec,
                request.ChannelSpecXml,
                request.SampleCatalogXml,
                0.72,
                request.ExpectedSourceCategoryKey,
                request.ExpectedChannelId,
                profileNotes);

            // Turn internal objects into JSON the client can rely on.
            var response = new GenerateMappingResponse
            {
                Mappings = new MappingResultDto
                {
                    Selected = mappings.Selected.Select(m =>                     new MappingCandidateDto
                    {
                        SourceKey = m.SourceKey,
                        TargetKey = m.TargetKey,
                        Score = m.Score,
                        Rationale = m.Rationale,
                        SourceXPath = m.SourceXPath,
                        NeedsReview = m.NeedsReview,
                        Diagnostics = m.Diagnostics
                    }).ToList(),
                    UnmappedSource = mappings.UnmappedSource.ToList(),
                    UnmappedRequiredTarget = mappings.UnmappedRequiredTarget.ToList()
                },
                Xslt = xslt,
                Validation = new ValidationReportDto
                {
                    XsltCompiles = validation.XsltCompiles,
                    TransformSucceeded = validation.TransformSucceeded,
                    Errors = validation.Errors.ToList()
                },
                Warnings = warnings.ToList(),
                Inference = new InferenceMetadataDto
                {
                    InferredChannelSpec = inferenceUsed,
                    Strategy = inferenceUsed ? "template-first" : null,
                    CatalogProfileKey = inferredProfileKey,
                    Confidence = inferenceConfidence
                }
            };

            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in Generate");
            return StatusCode(500, new { error = "An unexpected error occurred", detail = ex.Message });
        }
    }

    /// <summary>
    /// Same request body as <c>POST /api/Mapping/generate</c>, but the response body is the generated XSLT only (<c>application/xml</c>).
    /// Swagger shows it as XML (not nested inside JSON) and browsers can open the result like a file.
    /// </summary>
    [HttpPost("generate/xslt")]
    [Produces("application/xml", "text/xml")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult GenerateXslt([FromBody] GenerateMappingRequest request)
    {
        try
        {
            // Same request checks as JSON, but the body is only the XSLT file (handy for tools and browsers).
            var prep = PrepareGenerateRequest(request, out var profileNotes, out _, out _, out _);
            if (prep != null)
                return prep;

            var (_, xslt, _, _) = _mappingService.Generate(
                request.QuiptSpec,
                request.QuiptSpecXml,
                request.ChannelSpec,
                request.ChannelSpecXml,
                request.SampleCatalogXml,
                0.72,
                request.ExpectedSourceCategoryKey,
                request.ExpectedChannelId,
                profileNotes);

            Response.Headers.ContentDisposition = "inline; filename=\"mapping.xslt\"";
            return Content(xslt, "application/xml", System.Text.Encoding.UTF8);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in GenerateXslt");
            return StatusCode(500, new { error = "An unexpected error occurred", detail = ex.Message });
        }
    }

    /// <summary>
    /// Applies catalog profile expansion and template-first channel inference. Mutates <paramref name="request"/>.
    /// Returns a bad result to return from the action, or <c>null</c> if the request is ready for <see cref="MappingService.Generate"/>.
    /// </summary>
    private IActionResult? PrepareGenerateRequest(
        GenerateMappingRequest request,
        out IReadOnlyList<string>? profileNotes,
        out bool inferenceUsed,
        out string? inferredProfileKey,
        out string? inferenceConfidence)
    {
        profileNotes = null;
        inferenceUsed = false;
        inferredProfileKey = null;
        inferenceConfidence = null;

        // If the client passed catalogProfileKey, load that demo bundle (Quipt + channel + sample XML).
        if (!string.IsNullOrWhiteSpace(request.CatalogProfileKey))
        {
            if (!_catalogProfiles.TryGet(request.CatalogProfileKey!, out var prof))
                return BadRequest(new { error = $"Unknown catalogProfileKey: {request.CatalogProfileKey}" });
            var expanded = CatalogProfilePayloadBuilder.Build(request.CatalogProfileKey!, _catalogProfiles);
            request.QuiptSpec = expanded.QuiptSpec;
            request.QuiptSpecXml = null;
            request.ChannelSpec = expanded.ChannelSpec;
            request.ChannelSpecXml = null;
            request.SampleCatalogXml = expanded.SampleCatalogXml;
            request.ExpectedSourceCategoryKey ??= expanded.ExpectedSourceCategoryKey;
            request.ExpectedChannelId ??= expanded.ExpectedChannelId;
            profileNotes = prof.Notes;
        }

        // Need Quipt data unless a profile above already filled it in.
        if (request.QuiptSpec == null && string.IsNullOrWhiteSpace(request.QuiptSpecXml))
        {
            return BadRequest(new
            {
                error = "Either quiptSpec, quiptSpecXml, or catalogProfileKey must be provided.",
                hint = "Wrap your Quipt category JSON as \"quiptSpec\": { \"id\", \"name\", \"attributes\" }, set \"catalogProfileKey\" (e.g. desktops_ebay), or POST the same object with a sibling \"channelSpec\" for shorthand."
            });
        }

        // If no channel spec yet, try to pick a template from the Quipt id and optional marketplace hint.
        if (request.ChannelSpec == null && string.IsNullOrWhiteSpace(request.ChannelSpecXml))
        {
            var inferenceMode = string.IsNullOrWhiteSpace(request.InferenceMode)
                ? "template-first"
                : request.InferenceMode!.Trim().ToLowerInvariant();

            if (inferenceMode != "off")
            {
                var sourceSpecId = TryReadSourceSpecId(request, out var sourceCategoryKeyHint);
                request.ExpectedSourceCategoryKey ??= sourceCategoryKeyHint;
                var inferred = _catalogProfiles.InferTemplateProfile(
                    sourceSpecId,
                    request.ExpectedSourceCategoryKey,
                    request.MarketplaceHint);

                if (inferred != null)
                {
                    var channelJson = _catalogProfiles.ReadAllText(inferred.ChannelSpecRelativePath);
                    using var channelDoc = System.Text.Json.JsonDocument.Parse(channelJson);
                    request.ChannelSpec = channelDoc.RootElement.Clone();
                    request.ChannelSpecXml = null;
                    request.ExpectedChannelId ??= inferred.ChannelSpecId;
                    request.ExpectedSourceCategoryKey ??= inferred.SourceCategoryKey;
                    if (string.IsNullOrWhiteSpace(request.SampleCatalogXml))
                        request.SampleCatalogXml = _catalogProfiles.ReadAllText(inferred.SampleXmlRelativePath);

                    inferenceUsed = true;
                    inferredProfileKey = inferred.ProfileKey;
                    inferenceConfidence = string.IsNullOrWhiteSpace(request.MarketplaceHint) ? "medium" : "high";
                    var note = $"Inferred channelSpec from catalog profile '{inferred.ProfileKey}' (template-first mode).";
                    profileNotes = profileNotes == null ? new[] { note } : profileNotes.Append(note).ToArray();
                }
            }
        }

        // Still missing channel data → return 400 with tips in the JSON body.
        if (request.ChannelSpec == null && string.IsNullOrWhiteSpace(request.ChannelSpecXml))
        {
            return BadRequest(new
            {
                error = "Either channelSpec, channelSpecXml, or catalogProfileKey must be provided.",
                hint = "Include \"channelSpec\": { ... } next to \"quiptSpec\", use \"catalogProfileKey\", or set \"inferenceMode\":\"template-first\" with optional \"marketplaceHint\" (amazon|ebay) to auto-infer channel template."
            });
        }

        return null;
    }

    // Read the Quipt spec "id" from JSON or XML so we can pick the right channel template.
    private string? TryReadSourceSpecId(GenerateMappingRequest request, out string? sourceCategoryHint)
    {
        sourceCategoryHint = null;
        try
        {
            if (request.QuiptSpec is { } q)
            {
                if (q.TryGetProperty("id", out var id) && id.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var sourceId = id.GetString();
                    sourceCategoryHint = MapSourceSpecId(sourceId);
                    return sourceId;
                }
            }

            if (!string.IsNullOrWhiteSpace(request.QuiptSpecXml))
            {
                var parsed = _quiptAdapter.ParseXml(request.QuiptSpecXml!);
                sourceCategoryHint = MapSourceSpecId(parsed.Id);
                return parsed.Id;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not read source spec id for template inference");
        }

        return null;
    }

    // Map common Quipt ids to short bucket names the profile table uses (desktops, laptops, phones).
    private static string? MapSourceSpecId(string? sourceSpecId)
    {
        if (string.IsNullOrWhiteSpace(sourceSpecId)) return null;
        var s = sourceSpecId.Trim().ToLowerInvariant();
        if (s is "desktop-pcs" or "desktops") return "desktops";
        if (s is "laptop-pcs" or "laptops" or "notebook-pcs") return "laptops";
        if (s is "smartphones" or "cellular-phones" or "cell-phones") return "smartphones";
        return null;
    }
}
