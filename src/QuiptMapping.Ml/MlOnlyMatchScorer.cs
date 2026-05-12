using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;

namespace QuiptMapping.Ml;

// Thin IMatchScorer that trusts only the tabular ONNX head (zero heuristic contribution).

/// <summary>
/// Uses ML probability only; falls back to 0 if model missing.
/// </summary>
public class MlOnlyMatchScorer : IMatchScorer
{
    private readonly MlScorer _ml;
    private readonly MlConfig _config;

    public MlOnlyMatchScorer(MlScorer ml, MlConfig config)
    {
        _ml = ml;
        _config = config;
    }

    public MatchScoreResult Score(AttributeModel source, AttributeModel target, MatchScoringContext context)
    {
        // Null probability from missing model maps to 0.0 with explicit diagnostics.
        var mlProb = _ml.PredictProbability(source, target);
        var p = mlProb ?? 0.0;
        var diag = new Dictionary<string, object>
        {
            ["ml_probability"] = Math.Round(p, 4),
            ["heuristic_score"] = 0.0,
            ["hybrid_score"] = Math.Round(p, 4),
            ["threshold"] = _config.Threshold
        };
        return new MatchScoreResult(p, 0, mlProb, diag);
    }
}
