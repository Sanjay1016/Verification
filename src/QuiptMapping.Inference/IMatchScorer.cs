using QuiptMapping.Domain.Models;

namespace QuiptMapping.Inference;

// Scorer abstraction + context bag passed into heuristic/ML/hybrid implementations.

/// <summary>
/// Pluggable scorer for (source, target) attribute pairs. Used by heuristic, ML, and hybrid modes.
/// </summary>
public interface IMatchScorer
{
    /// <summary>
    /// Scores a candidate mapping. FinalScore is in [0,1] for ranking and thresholding.
    /// </summary>
    MatchScoreResult Score(AttributeModel source, AttributeModel target, MatchScoringContext context);
}

/// <summary>
/// Optional context for scoring (category ids, full specs for future use).
/// </summary>
public class MatchScoringContext
{
    public CategoryModel? SourceCategory { get; init; }
    public CategoryModel? TargetCategory { get; init; }
    public string? CategoryId { get; init; }
    public string? ChannelId { get; init; }
}

/// <summary>
/// Result of match scoring (heuristic + optional ML).
/// </summary>
public record MatchScoreResult(
    double FinalScore,
    double HeuristicComponent,
    double? MlProbability,
    IReadOnlyDictionary<string, object> Diagnostics);
