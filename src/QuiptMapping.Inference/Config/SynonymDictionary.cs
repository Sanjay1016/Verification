using System.Text.Json;

namespace QuiptMapping.Inference.Config;

// Synonym groups from JSON: global lists plus optional per-category overrides for token bridges.

/// <summary>
/// Loads and provides synonym lookups from a JSON config file.
/// Supports bidirectional synonyms, phrase synonyms, and optional per-category groups that override/extend global groups for those terms.
/// </summary>
public class SynonymDictionary
{
    private readonly IReadOnlyDictionary<string, string> _globalCanonicalByTerm;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _globalSynonymsByCanonical;
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _categoryCanonicalByTerm;
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> _categorySynonymsByCanonical;

    public SynonymDictionary(
        IReadOnlyList<IReadOnlyList<string>> globalGroups,
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<string>>>? categoryGroups = null)
    {
        BuildMaps(globalGroups, out _globalCanonicalByTerm, out _globalSynonymsByCanonical);

        var catCanon = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var catSyn = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>(StringComparer.OrdinalIgnoreCase);

        if (categoryGroups != null)
        {
            // Each named category bucket gets its own term→canonical maps cloned from group lists.
            foreach (var (rawKey, groups) in categoryGroups)
            {
                var key = NormalizeCategoryKey(rawKey);
                if (string.IsNullOrEmpty(key)) continue;
                BuildMaps(groups, out var byTerm, out var byCanon);
                catCanon[key] = byTerm;
                catSyn[key] = byCanon;
            }
        }

        _categoryCanonicalByTerm = catCanon;
        _categorySynonymsByCanonical = catSyn;
    }

    private static void BuildMaps(
        IReadOnlyList<IReadOnlyList<string>> groups,
        out IReadOnlyDictionary<string, string> canonicalByTerm,
        out IReadOnlyDictionary<string, IReadOnlyList<string>> synonymsByCanonical)
    {
        var cbt = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sbc = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            // First entry is canonical; remaining entries are alternate surfaces for that concept.
            if (group.Count == 0) continue;
            var canonical = group[0].Trim().ToLowerInvariant();
            var allTerms = group.Select(t => t.Trim().ToLowerInvariant()).Distinct().ToList();
            sbc[canonical] = allTerms;

            foreach (var term in allTerms)
                cbt[term] = canonical;
        }

        canonicalByTerm = cbt;
        synonymsByCanonical = sbc;
    }

    private static string NormalizeCategoryKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        return key.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Gets the canonical form for a term (or the term itself if not in dictionary).
    /// When <paramref name="categoryKey"/> is set, category-specific groups are consulted first, then global.
    /// </summary>
    public string GetCanonical(string term, string? categoryKey = null)
    {
        // Category map wins when present; otherwise fall back to global synonym groups.
        if (string.IsNullOrWhiteSpace(term)) return term;
        var key = term.Trim().ToLowerInvariant();

        var ck = NormalizeCategoryKey(categoryKey);
        if (ck.Length > 0
            && _categoryCanonicalByTerm.TryGetValue(ck, out var catMap)
            && catMap.TryGetValue(key, out var catCanonical))
            return catCanonical;

        return _globalCanonicalByTerm.TryGetValue(key, out var canonical) ? canonical : key;
    }

    /// <summary>
    /// Gets all synonyms for a term (including the term itself), using category bucket when provided.
    /// </summary>
    public IReadOnlyList<string> GetSynonyms(string term, string? categoryKey = null)
    {
        if (string.IsNullOrWhiteSpace(term)) return Array.Empty<string>();
        var canonical = GetCanonical(term, categoryKey);
        var ck = NormalizeCategoryKey(categoryKey);
        if (ck.Length > 0
            && _categorySynonymsByCanonical.TryGetValue(ck, out var catSyn)
            && catSyn.TryGetValue(canonical, out var catList))
            return catList;

        return _globalSynonymsByCanonical.TryGetValue(canonical, out var list) ? list : new[] { term.Trim().ToLowerInvariant() };
    }

    /// <summary>
    /// Returns true if the two terms are synonyms (same canonical, different surface forms).
    /// </summary>
    public bool AreSynonyms(string term1, string term2, string? categoryKey = null)
    {
        if (string.IsNullOrWhiteSpace(term1) || string.IsNullOrWhiteSpace(term2)) return false;
        if (string.Equals(term1.Trim(), term2.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        return string.Equals(GetCanonical(term1, categoryKey), GetCanonical(term2, categoryKey), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True if any token from the source side matches any token from the target side via the synonym dictionary (not identical strings).
    /// </summary>
    public bool SynonymBridgeBetweenTokenSets(
        IReadOnlySet<string> sourceTokens,
        IReadOnlySet<string> targetTokens,
        string? categoryKey = null)
    {
        // O(n²) pairwise check: true when any pair are non-equal synonyms under the same canonical.
        foreach (var s in sourceTokens)
        {
            if (string.IsNullOrWhiteSpace(s)) continue;
            foreach (var t in targetTokens)
            {
                if (string.IsNullOrWhiteSpace(t)) continue;
                if (AreSynonyms(s, t, categoryKey)) return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Loads from a JSON file. Supports <c>groups</c> and optional <c>categories.{desktops|laptops|smartphones}.groups</c>.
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
        var globalGroups = ParseGroupsArray(root, "groups");
        var categoryGroups = ParseCategories(root);
        return new SynonymDictionary(globalGroups, categoryGroups);
    }

    private static IReadOnlyList<IReadOnlyList<string>> ParseGroupsArray(JsonElement root, string propertyName)
    {
        // Walk JSON array-of-arrays into trimmed non-empty string lists.
        var groups = new List<IReadOnlyList<string>>();
        if (!root.TryGetProperty(propertyName, out var groupsEl) || groupsEl.ValueKind != JsonValueKind.Array)
            return groups;

        foreach (var arr in groupsEl.EnumerateArray())
        {
            if (arr.ValueKind != JsonValueKind.Array) continue;
            var list = arr.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (list.Count > 0) groups.Add(list);
        }

        return groups;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<string>>>? ParseCategories(JsonElement root)
    {
        // Optional categories.{name}.groups mirrors top-level groups shape.
        if (!root.TryGetProperty("categories", out var catEl) || catEl.ValueKind != JsonValueKind.Object)
            return null;

        var dict = new Dictionary<string, IReadOnlyList<IReadOnlyList<string>>>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in catEl.EnumerateObject())
        {
            var name = prop.Name.Trim();
            if (string.IsNullOrEmpty(name)) continue;
            var inner = prop.Value;
            var groups = ParseGroupsArray(inner, "groups");
            if (groups.Count > 0)
                dict[name] = groups;
        }

        return dict.Count == 0 ? null : dict;
    }

    /// <summary>
    /// Creates an empty dictionary (no synonyms).
    /// </summary>
    public static SynonymDictionary Empty => new(Array.Empty<IReadOnlyList<string>>(), null);
}
