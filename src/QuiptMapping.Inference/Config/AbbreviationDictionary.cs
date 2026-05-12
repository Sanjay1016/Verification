using System.Text.Json;

namespace QuiptMapping.Inference.Config;

// JSON-backed abbreviation table used before synonym canonicalization in NormalizationPipeline.

/// <summary>
/// Loads and provides abbreviation expansion from a JSON config file.
/// </summary>
public class AbbreviationDictionary
{
    private readonly IReadOnlyDictionary<string, string> _expansions;

    public AbbreviationDictionary(IReadOnlyDictionary<string, string> abbreviations)
    {
        _expansions = new Dictionary<string, string>(abbreviations, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Expands an abbreviation to its full form, or returns the input if not found.
    /// </summary>
    public string Expand(string abbreviation)
    {
        if (string.IsNullOrWhiteSpace(abbreviation)) return abbreviation;
        var key = abbreviation.Trim().ToLowerInvariant();
        return _expansions.TryGetValue(key, out var expansion) ? expansion : abbreviation;
    }

    /// <summary>
    /// Loads from a JSON file. Expected format: { "abbreviations": { "abbr": "expansion", ... } }
    /// </summary>
    public static AbbreviationDictionary LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    /// <summary>
    /// Loads from a JSON string.
    /// </summary>
    public static AbbreviationDictionary LoadFromJson(string json)
    {
        // Accept root.abbreviations object of string→expansion pairs (lowercased).
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (root.TryGetProperty("abbreviations", out var abbrEl) && abbrEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in abbrEl.EnumerateObject())
            {
                var expansion = prop.Value.GetString() ?? "";
                if (!string.IsNullOrWhiteSpace(expansion))
                    dict[prop.Name.Trim().ToLowerInvariant()] = expansion.Trim().ToLowerInvariant();
            }
        }

        return new AbbreviationDictionary(dict);
    }

    /// <summary>
    /// Creates an empty dictionary (no expansions).
    /// </summary>
    public static AbbreviationDictionary Empty => new(new Dictionary<string, string>());
}
