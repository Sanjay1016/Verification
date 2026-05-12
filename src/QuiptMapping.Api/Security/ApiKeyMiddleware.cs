using System.Net.Mime;
using System.Text.Json;

namespace QuiptMapping.Api.Security;

// Middleware: optional header check limited to /api routes; everything else passes through.

/// <summary>
/// When <see cref="ApiSecurityOptions.RequireApiKey"/> is true and <see cref="ApiSecurityOptions.ValidKeySet"/> is non-empty,
/// requires the configured header on <c>/api/*</c> requests only (static UI and Swagger remain reachable for local demos).
/// </summary>
public sealed class ApiKeyMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ApiSecurityOptions _options;
    private readonly ILogger<ApiKeyMiddleware> _logger;

    public ApiKeyMiddleware(RequestDelegate next, ApiSecurityOptions options, ILogger<ApiKeyMiddleware> logger)
    {
        _next = next;
        _options = options;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Feature off or no keys configured → behave as no-op pipeline stage.
        if (!_options.RequireApiKey || _options.ValidKeySet.Count == 0)
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path.Value ?? "";
        if (!IsApiPath(path))
        {
            // Health, static, Swagger, etc. stay open when API keys are enabled.
            await _next(context);
            return;
        }

        // Missing/invalid keys stop early with JSON 401 payloads.
        if (!context.Request.Headers.TryGetValue(_options.HeaderName, out var provided) ||
            string.IsNullOrWhiteSpace(provided))
        {
            await WriteUnauthorizedAsync(context, "Missing API key.");
            return;
        }

        if (!_options.ValidKeySet.Contains(provided.ToString().Trim()))
        {
            _logger.LogWarning("Rejected API request: invalid API key for {Path}", path);
            await WriteUnauthorizedAsync(context, "Invalid API key.");
            return;
        }

        await _next(context);
    }

    private static bool IsApiPath(string path) =>
        path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/api", StringComparison.OrdinalIgnoreCase);

    private static async Task WriteUnauthorizedAsync(HttpContext context, string message)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = MediaTypeNames.Application.Json;
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = message }));
    }
}
