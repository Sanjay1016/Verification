using QuiptMapping.Inference.Normalization;

namespace QuiptMapping.Inference.Scoring;

/// <summary>
/// Computes similarity with token Jaccard, Levenshtein, optional partial matches,
/// displayName weighting, and token conflict penalties. Score stays in [0,1].
/// </summary>
public class WeightedScorer
{
    private readonly NormalizationPipeline _pipeline;

    /// <summary>
    /// Tokens that indicate conflicting concepts - if one string has "color" and the other "storage", penalize.
    /// </summary>
    private static readonly IReadOnlyList<IReadOnlySet<string>> ConflictGroups = new[]
    {
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "color", "colour", "finish", "hue" },
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "storage", "capacity", "size", "harddrive", "ssd", "hdd" },
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "weight", "mass" },
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "screen", "display", "diagonal" },
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ram", "memory" }
    };

    public WeightedScorer(NormalizationPipeline pipeline)
    {
        _pipeline = pipeline;
    }

    /// <summary>
    /// Computes a weighted similarity score between two attribute representations.
    /// </summary>
    /// <param name="sourceKey">Source attribute key.</param>
    /// <param name="sourceDisplayName">Source display name (optional).</param>
    /// <param name="targetKey">Target attribute key.</param>
    /// <param name="targetDisplayName">Target display name (optional).</param>
    /// <returns>Score components and final score in [0,1].</returns>
    public ScoreResult Compute(
        string? sourceKey,
        string? sourceDisplayName,
        string? targetKey,
        string? targetDisplayName)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) && string.IsNullOrWhiteSpace(sourceDisplayName)) return new ScoreResult(0, 0, 0, 0, false, 0);
        if (string.IsNullOrWhiteSpace(targetKey) && string.IsNullOrWhiteSpace(targetDisplayName)) return new ScoreResult(0, 0, 0, 0, false, 0);

        var srcKeyNorm = _pipeline.Normalize(sourceKey);
        var tgtKeyNorm = _pipeline.Normalize(targetKey);
        var srcDispNorm = _pipeline.Normalize(sourceDisplayName);
        var tgtDispNorm = _pipeline.Normalize(targetDisplayName);

        var srcKeyTokens = _pipeline.GetNormalizedTokens(sourceKey).ToHashSet();
        var tgtKeyTokens = _pipeline.GetNormalizedTokens(targetKey).ToHashSet();
        var srcDispTokens = string.IsNullOrWhiteSpace(sourceDisplayName) ? new HashSet<string>() : _pipeline.GetNormalizedTokens(sourceDisplayName).ToHashSet();
        var tgtDispTokens = string.IsNullOrWhiteSpace(targetDisplayName) ? new HashSet<string>() : _pipeline.GetNormalizedTokens(targetDisplayName).ToHashSet();

        // Token Jaccard: key vs key
        var keyTokenOverlap = ComputeJaccard(srcKeyTokens, tgtKeyTokens);
        // Token Jaccard: display vs display (when available)
        var dispTokenOverlap = (srcDispTokens.Count > 0 && tgtDispTokens.Count > 0)
            ? ComputeJaccard(srcDispTokens, tgtDispTokens)
            : 0;

        // Combined tokens for cross-key-display matching
        var srcAllTokens = srcKeyTokens.Union(srcDispTokens).ToHashSet();
        var tgtAllTokens = tgtKeyTokens.Union(tgtDispTokens).ToHashSet();
        var allTokenOverlap = ComputeJaccard(srcAllTokens, tgtAllTokens);

        // Levenshtein on normalized full string (key vs key)
        var keyLevenshtein = 1.0 - NormalizedLevenshtein(srcKeyNorm, tgtKeyNorm);

        // Synonym hit: did we match via synonym?
        var synonymHit = srcKeyNorm != sourceKey?.Trim().ToLowerInvariant() || tgtKeyNorm != targetKey?.Trim().ToLowerInvariant()
            ? allTokenOverlap > 0.5
            : false;

        // Conflict penalty: if source has "color" and target has "storage", penalize
        var conflictPenalty = ComputeConflictPenalty(srcAllTokens, tgtAllTokens);

        // Weight display higher when available: 0.4 key + 0.5 display + 0.1 Levenshtein
        double raw;
        if (srcDispTokens.Count > 0 && tgtDispTokens.Count > 0)
        {
            raw = 0.35 * keyTokenOverlap + 0.50 * dispTokenOverlap + 0.15 * keyLevenshtein;
        }
        else
        {
            raw = 0.60 * keyTokenOverlap + 0.40 * keyLevenshtein;
        }

        // Apply optional token-level partial match bonus (when not all tokens match but some do)
        if (allTokenOverlap > 0 && allTokenOverlap < 1.0 && raw < 0.9)
        {
            raw = Math.Max(raw, allTokenOverlap * 0.85); // slight boost for partial token overlap
        }

        var score = Math.Max(0, Math.Min(1, raw - conflictPenalty));

        return new ScoreResult(keyTokenOverlap, dispTokenOverlap, keyLevenshtein, conflictPenalty, synonymHit, score);
    }

    private static double ComputeJaccard(IEnumerable<string> set1, IEnumerable<string> set2)
    {
        var s1 = set1.ToHashSet();
        var s2 = set2.ToHashSet();
        var inter = s1.Intersect(s2).Count();
        var union = s1.Union(s2).Count();
        return union == 0 ? 1.0 : (double)inter / union;
    }

    private static double NormalizedLevenshtein(string s1, string s2)
    {
        var d = LevenshteinDistance(s1, s2);
        var maxLen = Math.Max(s1.Length, s2.Length);
        return maxLen == 0 ? 0 : d / (double)maxLen;
    }

    private static int LevenshteinDistance(string s1, string s2)
    {
        if (s1.Length == 0) return s2.Length;
        if (s2.Length == 0) return s1.Length;
        var m = s1.Length;
        var n = s2.Length;
        var d = new int[m + 1, n + 1];
        for (var i = 0; i <= m; i++) d[i, 0] = i;
        for (var j = 0; j <= n; j++) d[0, j] = j;
        for (var i = 1; i <= m; i++)
            for (var j = 1; j <= n; j++)
            {
                var cost = s1[i - 1] == s2[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        return d[m, n];
    }

    private static double ComputeConflictPenalty(IReadOnlySet<string> srcTokens, IReadOnlySet<string> tgtTokens)
    {
        var srcGroupIndices = ConflictGroups
            .Select((g, i) => (g, i))
            .Where(x => srcTokens.Any(t => x.g.Contains(t)))
            .Select(x => x.i)
            .ToHashSet();
        var tgtGroupIndices = ConflictGroups
            .Select((g, i) => (g, i))
            .Where(x => tgtTokens.Any(t => x.g.Contains(t)))
            .Select(x => x.i)
            .ToHashSet();

        if (srcGroupIndices.Count > 0 && tgtGroupIndices.Count > 0 && !srcGroupIndices.Overlaps(tgtGroupIndices))
            return 0.25; // Different concept groups (e.g. color vs storage)

        return 0;
    }
}

/// <summary>
/// Result of weighted scoring with component breakdown for explainability.
/// </summary>
public record ScoreResult(
    double TokenOverlap,
    double DisplayOverlap,
    double LevenshteinSimilarity,
    double ConflictPenalty,
    bool SynonymHit,
    double FinalScore);
