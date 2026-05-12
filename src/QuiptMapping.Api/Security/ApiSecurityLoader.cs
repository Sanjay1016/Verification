using System.Text.Json;

namespace QuiptMapping.Api.Security;

// Reads api_security.json from content root and materializes a trimmed ValidKeySet for middleware.

public static class ApiSecurityLoader
{
    /// <summary>Loads <c>config/api_security.json</c> from <paramref name="contentRoot"/> (or disables if missing).</summary>
    public static ApiSecurityOptions Load(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "config", "api_security.json");
        if (!File.Exists(path))
            return new ApiSecurityOptions();

        // Malformed files fail closed to “no security” so local dev keeps working.
        try
        {
            var json = File.ReadAllText(path);
            var o = JsonSerializer.Deserialize<ApiSecurityOptions>(json,
                       new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip })
                   ?? new ApiSecurityOptions();
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in o.ValidKeys)
            {
                if (!string.IsNullOrWhiteSpace(k))
                    set.Add(k.Trim());
            }

            return new ApiSecurityOptions
            {
                RequireApiKey = o.RequireApiKey,
                HeaderName = string.IsNullOrWhiteSpace(o.HeaderName) ? "X-Api-Key" : o.HeaderName.Trim(),
                ValidKeys = o.ValidKeys,
                ValidKeySet = set
            };
        }
        catch
        {
            return new ApiSecurityOptions();
        }
    }
}
