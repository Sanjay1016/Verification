using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;

namespace QuiptMapping.Ml;

// Featurizes (source,target) pairs for ONNX — column order must stay aligned with training/export.

/// <summary>
/// Extracts numeric features for ML training and inference (must match dataset.csv and ONNX input).
/// </summary>
public class FeatureExtractor
{
    private readonly NormalizationPipeline _pipeline;
    private readonly WeightedScorer _weighted;
    private readonly CompatibilityChecker _compatibility;
    private readonly AbbreviationDictionary _abbreviations;

    public FeatureExtractor(
        NormalizationPipeline pipeline,
        WeightedScorer weighted,
        CompatibilityChecker compatibility,
        AbbreviationDictionary abbreviations)
    {
        _pipeline = pipeline;
        _weighted = weighted;
        _compatibility = compatibility;
        _abbreviations = abbreviations;
    }

    /// <summary>
    /// Feature vector order (must match Python training and ONNX).
    /// </summary>
    public static readonly string[] FeatureNames =
    {
        "feat_token_jaccard",
        "feat_levenshtein",
        "feat_synonym_hit",
        "feat_abbrev_hit",
        "feat_type_compatible",
        "feat_required_target",
        "feat_enum_overlap",
        "feat_key_prefix_match",
        "feat_displayname_overlap"
    };

    public const int FeatureCount = 9;

    /// <summary>
    /// Computes feature vector and human-readable diagnostics.
    /// </summary>
    public (float[] Vector, Dictionary<string, object> Diagnostics) Extract(AttributeModel source, AttributeModel target)
    {
        // Reuse WeightedScorer + CompatibilityChecker signals, then pack a fixed-length float[].
        var sr = _weighted.Compute(source.Key, source.DisplayName, target.Key, target.DisplayName ?? target.Key);

        var srcKeyTokens = _pipeline.GetNormalizedTokens(source.Key).ToHashSet();
        var tgtKeyTokens = _pipeline.GetNormalizedTokens(target.Key).ToHashSet();
        var keyJaccard = Jaccard(srcKeyTokens, tgtKeyTokens);

        var srcDisp = string.IsNullOrWhiteSpace(source.DisplayName) ? new HashSet<string>() : _pipeline.GetNormalizedTokens(source.DisplayName).ToHashSet();
        var tgtDisp = string.IsNullOrWhiteSpace(target.DisplayName) ? new HashSet<string>() : _pipeline.GetNormalizedTokens(target.DisplayName).ToHashSet();
        var displayOverlap = (srcDisp.Count > 0 && tgtDisp.Count > 0) ? Jaccard(srcDisp, tgtDisp) : 0.0;

        var abbrevHit = HasAbbreviationHit(source.Key, target.Key) ? 1f : 0f;

        var typeMult = _compatibility.GetDataTypeMultiplier(source.DataType, target.DataType);
        var typeCompat = (float)Math.Min(1.0, typeMult / 1.1);

        var enumResult = _compatibility.GetEnumCompatibility(source, target);
        var enumOverlap = GetEnumOverlapScalar(source, target);

        var prefixMatch = KeyPrefixMatch(source.Key, target.Key) ? 1f : 0f;

        var vec = new float[FeatureCount]
        {
            (float)keyJaccard,
            (float)sr.LevenshteinSimilarity,
            sr.SynonymHit ? 1f : 0f,
            abbrevHit,
            typeCompat,
            target.Required ? 1f : 0f,
            (float)enumOverlap,
            prefixMatch,
            (float)displayOverlap
        };

        var diag = new Dictionary<string, object>();
        for (var i = 0; i < FeatureCount; i++)
            diag[FeatureNames[i]] = Math.Round(vec[i], 4);

        return (vec, diag);
    }

    private static double Jaccard(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 && b.Count == 0) return 1.0;
        var inter = a.Intersect(b).Count();
        var union = a.Union(b).Count();
        return union == 0 ? 1.0 : (double)inter / union;
    }

    private bool HasAbbreviationHit(string? sourceKey, string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || string.IsNullOrWhiteSpace(targetKey)) return false;
        foreach (var tok in _pipeline.GetNormalizedTokens(sourceKey))
        {
            var exp = _abbreviations.Expand(tok);
            if (!string.Equals(exp, tok, StringComparison.OrdinalIgnoreCase)) return true;
        }
        foreach (var tok in _pipeline.GetNormalizedTokens(targetKey))
        {
            var exp = _abbreviations.Expand(tok);
            if (!string.Equals(exp, tok, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static double GetEnumOverlapScalar(AttributeModel source, AttributeModel target)
    {
        var srcEnums = source.EnumValues ?? Array.Empty<string>();
        var tgtEnums = target.EnumValues ?? Array.Empty<string>();
        if (tgtEnums.Count == 0) return 1.0;
        if (srcEnums.Count == 0) return 0.0;
        var srcSet = srcEnums.Select(s => s.ToLowerInvariant()).ToHashSet();
        var tgtSet = tgtEnums.Select(s => s.ToLowerInvariant()).ToHashSet();
        var inter = srcSet.Intersect(tgtSet).Count();
        var union = srcSet.Union(tgtSet).Count();
        return union == 0 ? 0 : (double)inter / union;
    }

    private static bool KeyPrefixMatch(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        var la = a.Length;
        var lb = b.Length;
        var n = Math.Min(3, Math.Min(la, lb));
        if (n < 2) return false;
        return string.Equals(a.Substring(0, n), b.Substring(0, n), StringComparison.OrdinalIgnoreCase);
    }
}
