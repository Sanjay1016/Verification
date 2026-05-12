using System.Text.RegularExpressions;

namespace QuiptMapping.Inference;

// Token-level normalization: compound splits, punctuation stripping, hard-coded synonym expansion.

/// <summary>
/// Normalizes attribute keys for similarity comparison.
/// - Lowercase, tokenize, remove punctuation
/// - Expand synonyms via in-memory dictionary (screen->display, colour->color, weight->mass)
/// </summary>
public static class StringNormalizer
{
    private static readonly IReadOnlyDictionary<string, string> Synonyms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["screen"] = "display",
        ["screensize"] = "display",
        ["scrnsize"] = "display",
        ["colour"] = "color",
        ["colours"] = "color",
        ["weight"] = "mass",
        ["itemweight"] = "mass",
        ["capacity"] = "size",
        ["storage"] = "size",
        ["storsize"] = "size",
        ["hdsize"] = "size",
        ["ram"] = "memory",
        ["ramsize"] = "memory",
        ["processor"] = "cpu",
        ["cpunum"] = "cpu",
        ["gpu"] = "graphics",
        ["gpumodel"] = "graphics",
        ["resolution"] = "display",
        ["maxres"] = "display",
        ["nativeres"] = "display",
        ["model"] = "modelnumber",
        ["modelnbr"] = "modelnumber",
        ["modelnumber"] = "modelnumber",
        ["mpn"] = "modelnumber",
        ["brand"] = "manufacturer",
        ["make"] = "manufacturer"
    };

    /// <summary>
    /// Splits compound attribute keys before tokenization (e.g. RAMSIZE -> RAM SIZE).
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> CompoundSplits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["RAMSIZE"] = "RAM SIZE",
        ["SCRNSIZE"] = "SCREEN SIZE",
        ["HDSIZE"] = "HARD DRIVE SIZE",  // improves match with Hard_Drive_Capacity
        ["CPUNUM"] = "CPU NUM",
        ["GPUMODEL"] = "GPU MODEL",
        ["MODELNBR"] = "MODEL NBR",
        ["GENERICCOLOR"] = "COLOR",  // normalize to "color" for channel "Color" match
    };

    /// <summary>
    /// Normalizes a string for comparison: lowercase, tokenize, remove punctuation, expand synonyms.
    /// </summary>
    public static string Normalize(string? input)
    {
        // Empty strings normalize to empty; otherwise tokenize + map each token through synonyms.
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var tokens = Tokenize(input);
        var expanded = tokens.Select(t => Synonyms.TryGetValue(t, out var synonym) ? synonym : t);
        return string.Join(" ", expanded);
    }

    /// <summary>
    /// Tokenizes: lowercase, split on non-alphanumeric, remove empty.
    /// Applies compound splitting first (e.g. RAMSIZE -> RAM SIZE) for better token overlap.
    /// </summary>
    public static IReadOnlyList<string> Tokenize(string? input)
    {
        // Compound split table runs first; then non-alphanumeric → spaces and split on delimiters.
        if (string.IsNullOrWhiteSpace(input)) return Array.Empty<string>();

        var preprocess = input.Trim();
        if (CompoundSplits.TryGetValue(preprocess, out var expanded))
            preprocess = expanded;

        var cleaned = Regex.Replace(preprocess, @"[^\w\s]", " ");
        return cleaned.Split(new[] { ' ', '_', '-', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.ToLowerInvariant().Trim())
            .Where(t => t.Length > 0)
            .ToList();
    }

    /// <summary>
    /// Gets normalized tokens for a string.
    /// </summary>
    public static IEnumerable<string> GetNormalizedTokens(string? input)
    {
        // Reuse Tokenize, then apply synonym expansion per token (streaming variant of Normalize).
        var tokens = Tokenize(input);
        return tokens.Select(t => Synonyms.TryGetValue(t, out var synonym) ? synonym : t);
    }
}
