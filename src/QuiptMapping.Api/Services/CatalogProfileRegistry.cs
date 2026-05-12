using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuiptMapping.Api.Services;

// In-memory index over catalog_profiles.json with safe file reads and template-first candidate ranking.

/// <summary>
/// Loads <c>config/catalog_profiles.json</c> and resolves paths to demo specs and sample XML.
/// </summary>
public sealed class CatalogProfileRegistry
{
    private readonly string _projectRoot;
    private readonly IReadOnlyDictionary<string, CatalogProfileEntry> _byKey;

    public CatalogProfileRegistry(string projectRoot)
    {
        // Empty registry if config missing (local tests / partial checkouts).
        _projectRoot = projectRoot;
        var path = Path.Combine(projectRoot, "config", "catalog_profiles.json");
        if (!File.Exists(path))
        {
            _byKey = new Dictionary<string, CatalogProfileEntry>(StringComparer.OrdinalIgnoreCase);
            return;
        }

        var json = File.ReadAllText(path);
        var doc = JsonSerializer.Deserialize<CatalogProfilesFile>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var list = doc?.Profiles ?? new List<CatalogProfileEntry>();
        _byKey = list.ToDictionary(p => p.ProfileKey, StringComparer.OrdinalIgnoreCase);
    }

    public IEnumerable<CatalogProfileEntry> Profiles => _byKey.Values;

    public bool TryGet(string profileKey, out CatalogProfileEntry entry) =>
        _byKey.TryGetValue(profileKey, out entry!);

    public string ReadAllText(string relativeToProjectRoot)
    {
        // Prevent ../../../ escapes from bundled profile-relative paths.
        var full = Path.GetFullPath(Path.Combine(_projectRoot, relativeToProjectRoot.Replace('/', Path.DirectorySeparatorChar)));
        var rootFull = Path.GetFullPath(_projectRoot);
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Path escapes project root.");
        return File.ReadAllText(full);
    }

    public CatalogProfileEntry? InferTemplateProfile(
        string? sourceSpecId,
        string? expectedSourceCategoryKey,
        string? marketplaceHint)
    {
        // Narrow candidates by source category, optionally break ties with marketplace string hints.
        var candidates = GetTemplateCandidates(sourceSpecId, expectedSourceCategoryKey);
        if (candidates.Count == 0) return null;
        if (candidates.Count == 1) return candidates[0];

        if (!string.IsNullOrWhiteSpace(marketplaceHint))
        {
            // Normalize hint and match against profile key or channel display name substrings.
            var h = marketplaceHint.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "");
            var hinted = candidates
                .Where(p =>
                {
                    var nk = p.ProfileKey.Replace(" ", "", StringComparison.OrdinalIgnoreCase)
                        .Replace("_", "", StringComparison.OrdinalIgnoreCase)
                        .ToLowerInvariant();
                    var cn = p.ChannelName.Replace(" ", "", StringComparison.OrdinalIgnoreCase)
                        .Replace("_", "", StringComparison.OrdinalIgnoreCase)
                        .ToLowerInvariant();
                    return cn.Contains(h, StringComparison.OrdinalIgnoreCase)
                           || nk.Contains(h, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();
            if (hinted.Count == 1) return hinted[0];
            if (hinted.Count > 1) candidates = hinted;
        }

        // Default tie-break: prefer Amazon-flavored templates, then stable key ordering.
        return candidates
            .OrderByDescending(p => p.ChannelName.Contains("amazon", StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => p.ProfileKey, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    public List<CatalogProfileEntry> GetTemplateCandidates(string? sourceSpecId, string? expectedSourceCategoryKey)
    {
        // Merge explicit category hints with Quipt id → bucket mapping when needed.
        var sourceCategoryKey = NormalizeCategoryKey(expectedSourceCategoryKey) ?? MapSourceSpecId(sourceSpecId);
        if (sourceCategoryKey == null) return new List<CatalogProfileEntry>();
        return _byKey.Values
            .Where(p => string.Equals(p.SourceCategoryKey, sourceCategoryKey, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static string? NormalizeCategoryKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim().ToLowerInvariant();
        return s is "desktops" or "laptops" or "smartphones" ? s : null;
    }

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

public sealed class CatalogProfilesFile
{
    [JsonPropertyName("profiles")]
    public List<CatalogProfileEntry> Profiles { get; init; } = new();
}

public sealed class CatalogProfileEntry
{
    [JsonPropertyName("profileKey")]
    public string ProfileKey { get; init; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = "";

    [JsonPropertyName("sourceCategoryKey")]
    public string SourceCategoryKey { get; init; } = "";

    [JsonPropertyName("channelName")]
    public string ChannelName { get; init; } = "";

    [JsonPropertyName("channelCategoryKey")]
    public string ChannelCategoryKey { get; init; } = "";

    [JsonPropertyName("quiptSpecRelativePath")]
    public string QuiptSpecRelativePath { get; init; } = "";

    [JsonPropertyName("channelSpecRelativePath")]
    public string ChannelSpecRelativePath { get; init; } = "";

    [JsonPropertyName("goldMappingRelativePath")]
    public string GoldMappingRelativePath { get; init; } = "";

    [JsonPropertyName("sampleXmlRelativePath")]
    public string SampleXmlRelativePath { get; init; } = "";

    [JsonPropertyName("quiptSpecId")]
    public string QuiptSpecId { get; init; } = "";

    [JsonPropertyName("channelSpecId")]
    public string ChannelSpecId { get; init; } = "";

    [JsonPropertyName("notes")]
    public List<string> Notes { get; init; } = new();
}
