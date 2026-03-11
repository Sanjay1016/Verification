using System.Text.Json;

namespace QuiptMapping.Inference.Config;

/// <summary>
/// Loads and provides synonym lookups from a JSON config file.
/// Supports bidirectional synonyms and phrase synonyms (e.g., "screen size" &lt;-&gt; "display size").
/// </summary>
public class SynonymDictionary
{
    private readonly IReadOnlyDictionary<string, string> _canonicalByTerm;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _synonymsByCanonical;

    public SynonymDictionary(IReadOnlyList<IReadOnlyList<string>> groups)
    {
        var canonicalByTerm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var synonymsByCanonical = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            if (group.Count == 0) continue;
            var canonical = group[0].Trim().ToLowerInvariant();
            var allTerms = group.Select(t => t.Trim().ToLowerInvariant()).Distinct().ToList();
            synonymsByCanonical[canonical] = allTerms;

            foreach (var term in allTerms)
            {
                canonicalByTerm[term] = canonical;
            }
        }

        _canonicalByTerm = canonicalByTerm;
        _synonymsByCanonical = synonymsByCanonical;
    }

    /// <summary>
    /// Gets the canonical form for a term (or the term itself if not in dictionary).
    /// </summary>
    public string GetCanonical(string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return term;
        var key = term.Trim().ToLowerInvariant();
        return _canonicalByTerm.TryGetValue(key, out var canonical) ? canonical : key;
    }

    /// <summary>
    /// Gets all synonyms for a term (including the term itself).
    /// </summary>
    public IReadOnlyList<string> GetSynonyms(string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return Array.Empty<string>();
        var canonical = GetCanonical(term);
        return _synonymsByCanonical.TryGetValue(canonical, out var list) ? list : new[] { term.Trim().ToLowerInvariant() };
    }

    /// <summary>
    /// Returns true if the two terms are synonyms.
    /// </summary>
    public bool AreSynonyms(string term1, string term2)
    {
        if (string.IsNullOrWhiteSpace(term1) || string.IsNullOrWhiteSpace(term2)) return false;
        return string.Equals(GetCanonical(term1), GetCanonical(term2), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Loads from a JSON file. Expected format: { "groups": [ ["term1", "term2", ...], ... ] }
    /// </summary>
    public static SynonymDictionary LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    /// <summary>
    /// Loads from a JSON string.
    /// </summary>
    public static SynonymDictionary LoadFromJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var groups = new List<IReadOnlyList<string>>();

        if (root.TryGetProperty("groups", out var groupsEl) && groupsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var arr in groupsEl.EnumerateArray())
            {
                if (arr.ValueKind != JsonValueKind.Array) continue;
                var list = arr.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                if (list.Count > 0) groups.Add(list);
            }
        }

        return new SynonymDictionary(groups);
    }

    /// <summary>
    /// Creates an empty dictionary (no synonyms).
    /// </summary>
    public static SynonymDictionary Empty => new(Array.Empty<IReadOnlyList<string>>());
}
