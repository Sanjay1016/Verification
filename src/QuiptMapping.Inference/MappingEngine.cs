using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Diagnostics;
using QuiptMapping.Inference.XPath;

namespace QuiptMapping.Inference;

// Picks one best Quipt field for each shop field, using scores, types, and sample XML hints.

/// <summary>
/// Matches Quipt fields to shop fields using rules and optional ML scores.
/// </summary>
public class MappingEngine : IMappingEngine
{
    private readonly ILogger<MappingEngine> _logger;
    private readonly IMatchScorer _matchScorer;
    private readonly CompatibilityChecker _compatibility;
    private readonly XPathResolver _xpathResolver;

    public MappingEngine(
        ILogger<MappingEngine> logger,
        IMatchScorer matchScorer,
        CompatibilityChecker compatibility,
        XPathResolver xpathResolver)
    {
        _logger = logger;
        _matchScorer = matchScorer;
        _compatibility = compatibility;
        _xpathResolver = xpathResolver;
    }

    public MappingResult ComputeMappings(CategoryModel source, CategoryModel target, double scoreThreshold = 0.72, string? sampleCatalogXml = null)
    {
        // Walk each shop field and keep the best Quipt match that passes our score rules.
        var selected = new List<MappingCandidate>();
        var mappedSourceKeys = new HashSet<string>();
        var unmappedRequiredTargets = new List<string>();

        var ctx = new MatchScoringContext
        {
            SourceCategory = source,
            TargetCategory = target,
            CategoryId = source.Id,
            ChannelId = target.Id
        };

        // For each shop attribute, pick the top Quipt attribute that is still free to use.
        foreach (var targetAttr in target.Attributes)
        {
            var best = FindBestMatch(source, targetAttr, scoreThreshold, sampleCatalogXml, ctx, mappedSourceKeys);
            if (best != null)
            {
                selected.Add(best);
                mappedSourceKeys.Add(best.SourceKey);
            }
            else if (targetAttr.Required)
            {
                unmappedRequiredTargets.Add(targetAttr.Key);
                _logger.LogDebug("No mapping for required target {TargetKey}", targetAttr.Key);
            }
        }

        // Any Quipt field we never used goes in the "left over" list for the response.
        var unmappedSource = source.Attributes
            .Where(a => !mappedSourceKeys.Contains(a.Key))
            .Select(a => a.Key)
            .ToList();

        return new MappingResult
        {
            Selected = selected,
            UnmappedSource = unmappedSource,
            UnmappedRequiredTarget = unmappedRequiredTargets
        };
    }

    private MappingCandidate? FindBestMatch(
        CategoryModel source,
        AttributeModel targetAttr,
        double threshold,
        string? sampleCatalogXml,
        MatchScoringContext ctx,
        IReadOnlySet<string>? alreadyMappedSourceKeys = null)
    {
        // Try every Quipt field against this shop field; keep the winner by score (with a small XPath tweak).
        MappingCandidate? best = null;
        var bestScore = 0.0;
        var bestRank = 0.0;

        // Phones only: skip odd color matches when sample XML says we should (see helper).
        var skipSourceKeyForSmartphoneColor = SmartphoneColorPreference.ResolveExcludedSourceKeyForColorTarget(
            source, targetAttr, sampleCatalogXml, ctx, _xpathResolver);

        foreach (var sourceAttr in source.Attributes)
        {
            if (alreadyMappedSourceKeys != null
                && alreadyMappedSourceKeys.Contains(sourceAttr.Key))
                continue;

            if (skipSourceKeyForSmartphoneColor != null
                && string.Equals(sourceAttr.Key, skipSourceKeyForSmartphoneColor, StringComparison.OrdinalIgnoreCase))
                continue;

            // Add matcher score, enum check, and a small bump if sample XML does not back the XPath.
            var ms = _matchScorer.Score(sourceAttr, targetAttr, ctx);
            if (ms.FinalScore < 0.3) continue;

            var enumResult = _compatibility.GetEnumCompatibility(sourceAttr, targetAttr);

            var xpathResult = _xpathResolver.Resolve(sourceAttr.Key, sampleCatalogXml);
            var rankScore = ms.FinalScore + (xpathResult.Success ? 0.0 : -0.12);

            if (rankScore > bestRank)
            {
                bestRank = rankScore;
                bestScore = ms.FinalScore;
                var diagnostics = new Dictionary<string, object>(ms.Diagnostics);
                var sourceXPath = xpathResult.XPath ?? XPathResolver.FormatCatalogTypedValueXPath(sourceAttr.Key);

                var cappedScore = Math.Min(ms.FinalScore, 1.0);
                var decisionScore = TryGetDouble(diagnostics, "hybrid_score") ?? cappedScore;
                var decisionThreshold = TryGetDouble(diagnostics, "threshold") ?? threshold;
                var needsReview = decisionScore < decisionThreshold;
                if (!xpathResult.Success && !string.IsNullOrEmpty(xpathResult.Warning))
                    diagnostics["xpath_warning"] = xpathResult.Warning;
                else if (xpathResult.Success && !xpathResult.SampleValueNonEmpty)
                    diagnostics["xpath_verified_empty_sample"] = true;

                if (ctx.SourceCategory?.Id is { Length: > 0 } specId)
                    diagnostics["source_spec_id"] = specId;
                if (MappingWarningBuilder.MapQuiptSpecIdToCategoryKey(ctx.SourceCategory?.Id) is { } synCat)
                    diagnostics["synonym_category_key"] = synCat;

                var rationale = BuildRationale(diagnostics, enumResult);

                best = new MappingCandidate
                {
                    SourceKey = sourceAttr.Key,
                    TargetKey = targetAttr.Key,
                    Score = cappedScore,
                    Rationale = rationale,
                    SourceXPath = sourceXPath,
                    NeedsReview = needsReview,
                    Diagnostics = diagnostics
                };
            }
        }

        // Drop shaky "needs review" pairs with very low scores so callers do not trust bad guesses.
        if (best == null) return null;
        if (best.NeedsReview && bestScore < 0.5) return null;
        return best;
    }

    private static string BuildRationale(Dictionary<string, object> diag, (double Multiplier, bool NeedsReview) enumResult)
    {
        // Glue debug numbers into one short text line for the API response.
        var parts = new List<string>();
        if (diag.TryGetValue("token_overlap", out var to))
            parts.Add($"token_overlap={to}");
        if (diag.TryGetValue("levenshtein", out var lev))
            parts.Add($"levenshtein={lev}");
        if (diag.TryGetValue("ml_probability", out var ml))
            parts.Add($"ml={ml}");
        if (diag.TryGetValue("minilm_semantic_score", out var ms))
            parts.Add($"minilm={ms}");
        if (diag.TryGetValue("ml_effective", out var me))
            parts.Add($"ml_eff={me}");
        if (diag.TryGetValue("hybrid_score", out var hy))
            parts.Add($"hybrid={hy}");
        if (enumResult.NeedsReview) parts.Add("enum_needs_review");
        return string.Join("; ", parts);
    }

    private static double? TryGetDouble(IReadOnlyDictionary<string, object> diagnostics, string key)
    {
        // Scorers sometimes store numbers as int, float, or text—normalize to double? here.
        if (!diagnostics.TryGetValue(key, out var v) || v == null) return null;
        return v switch
        {
            double d => d,
            float f => f,
            decimal m => (double)m,
            int i => i,
            long l => l,
            string s when double.TryParse(s, out var p) => p,
            _ => null
        };
    }
}
