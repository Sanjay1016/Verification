using System.Text.Json.Serialization;

namespace QuiptMapping.Api.Security;

// Loaded from api_security.json: toggle API-key gate and configured header/allowed keys.

/// <summary>
/// Optional API access control (<c>config/api_security.json</c>). When enabled, requests to <c>/api/*</c>
/// must include a configured API key header (CSC234 test plan: endpoint access control).
/// </summary>
public sealed class ApiSecurityOptions
{
    [JsonPropertyName("requireApiKey")]
    public bool RequireApiKey { get; init; }

    [JsonPropertyName("headerName")]
    public string HeaderName { get; init; } = "X-Api-Key";

    [JsonPropertyName("validKeys")]
    public IReadOnlyList<string> ValidKeys { get; init; } = Array.Empty<string>();

    [JsonIgnore]
    public HashSet<string> ValidKeySet { get; init; } = new(StringComparer.Ordinal);
}
