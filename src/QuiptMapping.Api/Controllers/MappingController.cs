using Microsoft.AspNetCore.Mvc;
using QuiptMapping.Api.Models;
using QuiptMapping.Api.Services;
using System.Text.Json;

namespace QuiptMapping.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MappingController : ControllerBase
{
    private readonly MappingService _mappingService;
    private readonly ILogger<MappingController> _logger;

    public MappingController(MappingService mappingService, ILogger<MappingController> logger)
    {
        _mappingService = mappingService;
        _logger = logger;
    }

    /// <summary>
    /// Generates attribute mappings and XSLT from Quipt + Channel specs.
    /// </summary>
    [HttpPost("generate")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(GenerateMappingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<GenerateMappingResponse> Generate([FromBody] GenerateMappingRequest request)
    {
        try
        {
            if (request.QuiptSpec == null && string.IsNullOrWhiteSpace(request.QuiptSpecXml))
            {
                return BadRequest(new { error = "Either quiptSpec or quiptSpecXml must be provided" });
            }
            if (request.ChannelSpec == null && string.IsNullOrWhiteSpace(request.ChannelSpecXml))
            {
                return BadRequest(new { error = "Either channelSpec or channelSpecXml must be provided" });
            }

            var (mappings, xslt, validation) = _mappingService.Generate(
                request.QuiptSpec,
                request.QuiptSpecXml,
                request.ChannelSpec,
                request.ChannelSpecXml,
                request.SampleCatalogXml);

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
}
