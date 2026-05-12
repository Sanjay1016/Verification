using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using QuiptMapping.Api.Models;
using QuiptMapping.Api.Services;

namespace QuiptMapping.Api.Controllers;

// Read-only endpoints over bundled catalog demo profiles (list + prefilled Swagger payloads).

[ApiController]
[Route("api/[controller]")]
public class CatalogProfilesController : ControllerBase
{
    private readonly CatalogProfileRegistry _registry;
    private readonly ILogger<CatalogProfilesController> _logger;

    public CatalogProfilesController(CatalogProfileRegistry registry, ILogger<CatalogProfilesController> logger)
    {
        _registry = registry;
        _logger = logger;
    }

    /// <summary>
    /// Lists catalog demo profiles (desktops/laptops/smartphones × Amazon/eBay).
    /// </summary>
    [HttpGet]
    [Produces("application/json")]
    public ActionResult<IReadOnlyList<CatalogProfileSummaryDto>> List()
    {
        // Project registry metadata into stable DTOs ordered by profile key.
        var list = _registry.Profiles
            .Select(p => new CatalogProfileSummaryDto
            {
                ProfileKey = p.ProfileKey,
                DisplayName = p.DisplayName,
                SourceCategoryKey = p.SourceCategoryKey,
                ChannelName = p.ChannelName,
                ChannelCategoryKey = p.ChannelCategoryKey,
                QuiptSpecId = p.QuiptSpecId,
                ChannelSpecId = p.ChannelSpecId,
                Notes = p.Notes,
            })
            .OrderBy(p => p.ProfileKey)
            .ToList();
        return Ok(list);
    }

    /// <summary>
    /// Returns a ready-to-post <see cref="GenerateMappingRequest"/> body for Swagger or UI (includes embedded sample XML).
    /// </summary>
    [HttpGet("{profileKey}/payload")]
    [Produces("application/json")]
    public ActionResult<GenerateMappingRequest> GetPayload([FromRoute] string profileKey)
    {
        // Materialize files from the repo into a POSTable GenerateMappingRequest body.
        try
        {
            var body = CatalogProfilePayloadBuilder.Build(profileKey, _registry);
            return Ok(body);
        }
        // Unknown key vs missing asset on disk: both surface as 404 with distinct logging.
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Unknown catalog profile");
            return NotFound(new { error = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            _logger.LogWarning(ex, "Catalog asset missing");
            return NotFound(new { error = ex.Message });
        }
    }
}
