using QuiptMapping.Domain.Models;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Diagnostics;
using QuiptMapping.Inference.Scoring;

namespace QuiptMapping.Inference;

// Heuristic-only IMatchScorer: weighted textual similarity × type/enum compatibility.

/// <summary>
/// Heuristic-only scorer: WeightedScorer + CompatibilityChecker (Sprint 2 behavior).
/// </summary>
public class HeuristicMatchScorer : IMatchScorer
{
    private readonly WeightedScorer _weighted;
    private readonly CompatibilityChecker _compatibility;

    public HeuristicMatchScorer(WeightedScorer weighted, CompatibilityChecker compatibility)
    {
        _weighted = weighted;
        _compatibility = compatibility;
    }

    public MatchScoreResult Score(AttributeModel source, AttributeModel target, MatchScoringContext context)
    {
        // Category-aware synonym bucket improves display/key overlap for certain Quipt ids.
        var synonymCategoryKey = MappingWarningBuilder.MapQuiptSpecIdToCategoryKey(context.SourceCategory?.Id);
        var sr = _weighted.Compute(
            source.Key,
            source.DisplayName,
            target.Key,
            target.DisplayName ?? target.Key,
            synonymCategoryKey);

        var raw = sr.FinalScore;
        if (raw < 0.3)
        {
            // Fast-path zero score with minimal diagnostics so the engine can skip heavy work.
            var early = new Dictionary<string, object>
            {
                ["token_overlap"] = Math.Round(sr.TokenOverlap, 3),
                ["levenshtein"] = Math.Round(sr.LevenshteinSimilarity, 3),
                ["synonym_hit"] = sr.SynonymHit
            };
            if (synonymCategoryKey != null)
                early["synonym_category_key"] = synonymCategoryKey;
            return new MatchScoreResult(0, 0, null, early);
        }

        // Apply data-type and enum-set multipliers, cap at 1.0, and emit full diagnostic bag.
        var typeMult = _compatibility.GetDataTypeMultiplier(source.DataType, target.DataType);
        var enumResult = _compatibility.GetEnumCompatibility(source, target);
        var compatMult = typeMult * enumResult.Multiplier;
        var score = Math.Min(raw * compatMult, 1.0);

        var diagnostics = new Dictionary<string, object>
        {
            ["token_overlap"] = Math.Round(sr.TokenOverlap, 3),
            ["levenshtein"] = Math.Round(sr.LevenshteinSimilarity, 3),
            ["type_mult"] = typeMult,
            ["synonym_hit"] = sr.SynonymHit,
            ["heuristic_score"] = Math.Round(score, 4)
        };
        if (synonymCategoryKey != null)
            diagnostics["synonym_category_key"] = synonymCategoryKey;
        if (sr.DisplayOverlap > 0)
            diagnostics["display_overlap"] = Math.Round(sr.DisplayOverlap, 3);

        return new MatchScoreResult(score, score, null, diagnostics);
    }
}
