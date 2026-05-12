using System.Text.RegularExpressions;
using QuiptMapping.Inference.Config;

namespace QuiptMapping.Inference.Normalization;

// Config-driven token pipeline: collapse units, abbreviations, synonyms, light stemming.

/// <summary>
/// Extensible pipeline for normalizing attribute keys and display names before similarity comparison.
/// </summary>
public class NormalizationPipeline
{
    private readonly SynonymDictionary _synonyms;
    private readonly AbbreviationDictionary _abbreviations;
    private static readonly Regex NumberUnitPattern = new(@"(\d+)\s*([a-zA-Z]{1,4})\b", RegexOptions.Compiled);
    private static readonly Regex SnakeCaseSplit = new(@"_+", RegexOptions.Compiled);
    private static readonly Regex KebabCaseSplit = new(@"-+", RegexOptions.Compiled);
    private static readonly Regex CamelCaseSplit = new(@"([a-z])([A-Z])|([A-Z]+)([A-Z][a-z])", RegexOptions.Compiled);

    public NormalizationPipeline(SynonymDictionary synonyms, AbbreviationDictionary abbreviations)
    {
        _synonyms = synonyms;
        _abbreviations = abbreviations;
    }

    /// <summary>
    /// Normalizes a string: lowercase, split compounds, expand abbreviations, apply synonyms, basic plural stem.
    /// </summary>
    /// <param name="input">Raw text (key or display name).</param>
    /// <param name="synonymCategoryKey">Optional Quipt family key (<c>desktops</c>, <c>laptops</c>, <c>smartphones</c>) for category-scoped synonym groups.</param>
    public string Normalize(string? input, string? synonymCategoryKey = null)
    {
        // Empty in → empty out; else normalize numbers, tokenize, canonicalize via synonyms, stem plurals.
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var s = input.Trim();
        // Number normalization: "16 GB" -> "16gb" (collapse number+unit before tokenization)
        s = NumberUnitPattern.Replace(s, m => m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant());
        var tokens = GetSurfaceTokens(s);
        // Synonym expansion to canonical form
        tokens = tokens.Select(t => _synonyms.GetCanonical(t, synonymCategoryKey)).ToList();
        // Basic plural/singular
        tokens = tokens.Select(StemPlural).ToList();

        return string.Join(" ", tokens.Where(t => t.Length > 0));
    }

    /// <summary>
    /// Returns normalized tokens for a string.
    /// </summary>
    public IReadOnlyList<string> GetNormalizedTokens(string? input, string? synonymCategoryKey = null)
    {
        // Split fully normalized whitespace-separated tokens.
        if (string.IsNullOrWhiteSpace(input)) return Array.Empty<string>();
        var normalized = Normalize(input, synonymCategoryKey);
        return normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    /// <summary>
    /// True when any source token is linked to any target token via configured synonym groups (not identical strings).
    /// </summary>
    public bool SynonymBridgeBetweenTokenSets(
        IReadOnlySet<string> sourceTokens,
        IReadOnlySet<string> targetTokens,
        string? synonymCategoryKey = null) =>
        _synonyms.SynonymBridgeBetweenTokenSets(sourceTokens, targetTokens, synonymCategoryKey);

    /// <summary>
    /// Tokens after number collapse, splitting, and abbreviation expansion — before synonym canonicalization (for synonym-hit detection).
    /// </summary>
    public IReadOnlyList<string> GetSurfaceTokensForSynonyms(string? input)
    {
        // Same preprocessing as Normalize but stop before synonym canonicalization (for hit detection).
        if (string.IsNullOrWhiteSpace(input)) return Array.Empty<string>();
        var s = input.Trim();
        s = NumberUnitPattern.Replace(s, m => m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant());
        return GetSurfaceTokens(s);
    }

    private IReadOnlyList<string> GetSurfaceTokens(string sAfterNumberCollapse)
    {
        // Tokenize + expand abbreviations to feed synonym layer.
        var tokens = TokenizeWithSplitting(sAfterNumberCollapse);
        return tokens.Select(t => _abbreviations.Expand(t)).ToList();
    }

    /// <summary>
    /// Tokenizes with case/snake/kebab splitting, punctuation removal, lowercasing.
    /// </summary>
    private IReadOnlyList<string> TokenizeWithSplitting(string input)
    {
        // Lowercase path: strip punctuation, split delimiters, optionally break camelCase tokens.
        var cleaned = Regex.Replace(input, @"[^\w\s]", " ");
        // Split on whitespace, underscore, hyphen
        var parts = cleaned.Split(new[] { ' ', '_', '-', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        var result = new List<string>();

        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part)) continue;
            // Split camelCase only when mixed case (e.g. screenSize). All-caps codes like RAMSIZE stay one token.
            var hasLower = part.Any(char.IsLower);
            var hasUpper = part.Any(char.IsUpper);
            var camelSplit = hasLower && hasUpper
                ? CamelCaseSplit.Replace(part, "$1 $2$3 $4").Trim()
                : part.Trim();
            var subParts = camelSplit.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
            foreach (var sub in subParts)
            {
                var lower = sub.ToLowerInvariant().Trim();
                if (lower.Length > 0) result.Add(lower);
            }
        }

        return result;
    }

    /// <summary>
    /// Basic plural stemming: remove trailing 's', 'es', 'ies' (no heavy NLP).
    /// </summary>
    private static string StemPlural(string token)
    {
        // Naïve English plural chops only — good enough for listing attribute tokens.
        if (token.Length <= 2) return token;
        if (token.EndsWith("ies", StringComparison.OrdinalIgnoreCase) && token.Length > 4)
            return token[..^3] + "y";
        if (token.EndsWith("es", StringComparison.OrdinalIgnoreCase) && token.Length > 3)
            return token[..^2];
        if (token.EndsWith("s", StringComparison.OrdinalIgnoreCase) && !token.EndsWith("ss", StringComparison.OrdinalIgnoreCase) && token.Length > 2)
            return token[..^1];
        return token;
    }
}
