using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using IOFile = System.IO.File;

namespace QuiptMapping.Api.Controllers;

// Lightweight discovery of ONNX artifacts/metrics under artifacts/ml for ops dashboards.

/// <summary>
/// ML model status and metrics (Sprint 3).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class MlController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<MlController> _logger;

    public MlController(IWebHostEnvironment env, ILogger<MlController> logger)
    {
        _env = env;
        _logger = logger;
    }

    /// <summary>
    /// Returns whether ONNX model and metrics are available on disk.
    /// </summary>
    [HttpGet("status")]
    [Produces("application/json")]
    public ActionResult<object> Status()
    {
        // Resolve paths relative to repo root first, then fall back to content-root artifacts.
        var root = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "..", ".."));
        var artifacts = Path.Combine(root, "artifacts", "ml");
        var modelPath = Path.Combine(artifacts, "model.onnx");
        var metricsPath = Path.Combine(artifacts, "metrics.json");

        if (!IOFile.Exists(modelPath))
            modelPath = Path.Combine(_env.ContentRootPath, "artifacts", "ml", "model.onnx");
        if (!IOFile.Exists(metricsPath))
            metricsPath = Path.Combine(_env.ContentRootPath, "artifacts", "ml", "metrics.json");

        object? metrics = null;
        if (IOFile.Exists(metricsPath))
        {
            // Best-effort JSON parse for metrics blob; failures are non-fatal for status.
            try
            {
                var json = IOFile.ReadAllText(metricsPath);
                metrics = JsonSerializer.Deserialize<JsonElement>(json);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not read metrics.json");
            }
        }

        return Ok(new
        {
            modelLoaded = IOFile.Exists(modelPath),
            modelPath = IOFile.Exists(modelPath) ? Path.GetFullPath(modelPath) : null,
            metricsPath = IOFile.Exists(metricsPath) ? Path.GetFullPath(metricsPath) : null,
            metricsSummary = metrics
        });
    }
}
