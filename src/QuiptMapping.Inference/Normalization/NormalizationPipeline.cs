using System.Text.RegularExpressions;
using QuiptMapping.Inference.Config;

namespace QuiptMapping.Inference.Normalization;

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
    public string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var s = input.Trim();
        // Number normalization: "16 GB" -> "16gb" (collapse number+unit before tokenization)
        s = NumberUnitPattern.Replace(s, m => m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant());
        // Split snake_case, camelCase, kebab-case into tokens
        var tokens = TokenizeWithSplitting(s);
        // Abbreviation expansion
        tokens = tokens.Select(t => _abbreviations.Expand(t)).ToList();
        // Synonym expansion to canonical form
        tokens = tokens.Select(t => _synonyms.GetCanonical(t)).ToList();
        // Basic plural/singular
        tokens = tokens.Select(StemPlural).ToList();

        return string.Join(" ", tokens.Where(t => t.Length > 0));
    }

    /// <summary>
    /// Returns normalized tokens for a string.
    /// </summary>
    public IReadOnlyList<string> GetNormalizedTokens(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return Array.Empty<string>();
        var normalized = Normalize(input);
        return normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    /// <summary>
    /// Tokenizes with case/snake/kebab splitting, punctuation removal, lowercasing.
    /// </summary>
    private IReadOnlyList<string> TokenizeWithSplitting(string input)
    {
        // Replace punctuation with space
        var cleaned = Regex.Replace(input, @"[^\w\s]", " ");
        // Split on whitespace, underscore, hyphen
        var parts = cleaned.Split(new[] { ' ', '_', '-', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        var result = new List<string>();

        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part)) continue;
            // Split camelCase: "screenSize" -> "screen", "Size"
            var camelSplit = CamelCaseSplit.Replace(part, "$1 $2$3 $4").Trim();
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
