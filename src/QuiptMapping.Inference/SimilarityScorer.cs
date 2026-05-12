namespace QuiptMapping.Inference;

// Static string similarity: token Jaccard + normalized Levenshtein on synonym-expanded text.

/// <summary>
/// Computes similarity between two strings using token overlap and Levenshtein distance.
/// </summary>
public static class SimilarityScorer
{
    /// <summary>
    /// Combined score: 0.6 * token overlap + 0.4 * (1 - normalized Levenshtein).
    /// Returns value between 0 and 1.
    /// </summary>
    public static double ComputeSimilarity(string? s1, string? s2)
    {
        // Both empty → perfect; one empty → no similarity; else blend overlap + edit distance.
        if (string.IsNullOrWhiteSpace(s1) && string.IsNullOrWhiteSpace(s2)) return 1.0;
        if (string.IsNullOrWhiteSpace(s1) || string.IsNullOrWhiteSpace(s2)) return 0.0;

        var tokens1 = StringNormalizer.GetNormalizedTokens(s1).ToHashSet();
        var tokens2 = StringNormalizer.GetNormalizedTokens(s2).ToHashSet();

        var tokenOverlap = ComputeTokenOverlap(tokens1, tokens2);
        var norm1 = StringNormalizer.Normalize(s1);
        var norm2 = StringNormalizer.Normalize(s2);
        var levenshteinSim = 1.0 - (LevenshteinDistance(norm1, norm2) / (double)Math.Max(norm1.Length, norm2.Length));

        return 0.6 * tokenOverlap + 0.4 * Math.Max(0, levenshteinSim);
    }

    /// <summary>
    /// Jaccard-like token overlap: |intersection| / |union|.
    /// </summary>
    public static double ComputeTokenOverlap(IEnumerable<string> tokens1, IEnumerable<string> tokens2)
    {
        var set1 = tokens1.ToHashSet();
        var set2 = tokens2.ToHashSet();
        var intersection = set1.Intersect(set2).Count();
        var union = set1.Union(set2).Count();
        return union == 0 ? 1.0 : (double)intersection / union;
    }

    /// <summary>
    /// Levenshtein (edit) distance between two strings.
    /// </summary>
    public static int LevenshteinDistance(string s1, string s2)
    {
        // Classic DP edit distance with standard base cases and O(mn) fill.
        if (s1.Length == 0) return s2.Length;
        if (s2.Length == 0) return s1.Length;

        var m = s1.Length;
        var n = s2.Length;
        var d = new int[m + 1, n + 1];

        for (var i = 0; i <= m; i++) d[i, 0] = i;
        for (var j = 0; j <= n; j++) d[0, j] = j;

        for (var i = 1; i <= m; i++)
        {
            for (var j = 1; j <= n; j++)
            {
                var cost = s1[i - 1] == s2[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }

        return d[m, n];
    }
}
