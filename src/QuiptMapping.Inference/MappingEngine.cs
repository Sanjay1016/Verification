using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;
using QuiptMapping.Inference.XPath;

namespace QuiptMapping.Inference;

/// <summary>
/// Rule-based + semantic similarity mapping engine.
/// Uses WeightedScorer, CompatibilityChecker, XPathResolver for improved accuracy.
/// </summary>
public class MappingEngine : IMappingEngine
{
    private readonly ILogger<MappingEngine> _logger;
    private readonly WeightedScorer _scorer;
    private readonly CompatibilityChecker _compatibility;
    private readonly XPathResolver _xpathResolver;

    public MappingEngine(
        ILogger<MappingEngine> logger,
        WeightedScorer scorer,
        CompatibilityChecker compatibility,
        XPathResolver xpathResolver)
    {
        _logger = logger;
        _scorer = scorer;
        _compatibility = compatibility;
        _xpathResolver = xpathResolver;
    }

    public MappingResult ComputeMappings(CategoryModel source, CategoryModel target, double scoreThreshold = 0.72, string? sampleCatalogXml = null)
    {
        var selected = new List<MappingCandidate>();
        var mappedSourceKeys = new HashSet<string>();
        var unmappedRequiredTargets = new List<string>();

        foreach (var targetAttr in target.Attributes)
        {
            var best = FindBestMatch(source, targetAttr, scoreThreshold, sampleCatalogXml);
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

    private MappingCandidate? FindBestMatch(CategoryModel source, AttributeModel targetAttr, double threshold, string? sampleCatalogXml)
    {
        MappingCandidate? best = null;
        var bestScore = 0.0;

        foreach (var sourceAttr in source.Attributes)
        {
            var scoreResult = _scorer.Compute(
                sourceAttr.Key,
                sourceAttr.DisplayName,
                targetAttr.Key,
                targetAttr.DisplayName ?? targetAttr.Key);

            var rawScore = scoreResult.FinalScore;
            if (rawScore < 0.3) continue;

            var typeMult = _compatibility.GetDataTypeMultiplier(sourceAttr.DataType, targetAttr.DataType);
            var enumResult = _compatibility.GetEnumCompatibility(sourceAttr, targetAttr);
            var compatMult = typeMult * enumResult.Multiplier;

            var score = rawScore * compatMult;

            if (score > bestScore)
            {
                bestScore = score;
                var rationale = BuildRationale(scoreResult, typeMult, enumResult);
                var diagnostics = new Dictionary<string, object>
                {
                    ["token_overlap"] = Math.Round(scoreResult.TokenOverlap, 3),
                    ["levenshtein"] = Math.Round(scoreResult.LevenshteinSimilarity, 3),
                    ["type_mult"] = typeMult,
                    ["synonym_hit"] = scoreResult.SynonymHit
                };
                if (scoreResult.DisplayOverlap > 0)
                    diagnostics["display_overlap"] = Math.Round(scoreResult.DisplayOverlap, 3);

                var xpathResult = _xpathResolver.Resolve(sourceAttr.Key, sampleCatalogXml);
                var sourceXPath = xpathResult.XPath ?? string.Format(
                    "//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']/*[local-name()='string']",
                    sourceAttr.Key);

                var cappedScore = Math.Min(score, 1.0);
                var needsReview = cappedScore < threshold || enumResult.NeedsReview || !xpathResult.Success;
                if (!xpathResult.Success && !string.IsNullOrEmpty(xpathResult.Warning))
                    diagnostics["xpath_warning"] = xpathResult.Warning;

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

        if (best == null) return null;
        if (best.NeedsReview && bestScore < 0.5) return null;
        return best;
    }

    private static string BuildRationale(ScoreResult sr, double typeMult, (double Multiplier, bool NeedsReview) enumResult)
    {
        var parts = new List<string>
        {
            $"token_overlap={sr.TokenOverlap:F2}",
            $"levenshtein={sr.LevenshteinSimilarity:F2}",
            $"type={GetTypeLabel(typeMult)}"
        };
        if (sr.SynonymHit) parts.Add("synonym_hit=yes");
        if (enumResult.NeedsReview) parts.Add("enum_needs_review");
        return string.Join("; ", parts);
    }

    private static string GetTypeLabel(double mult)
    {
        if (mult >= 1.05) return "compatible";
        if (mult >= 0.95) return "compatible";
        if (mult >= 0.8) return "partial";
        return "incompatible";
    }
}
