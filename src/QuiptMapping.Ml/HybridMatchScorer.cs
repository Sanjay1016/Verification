using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;

namespace QuiptMapping.Ml;

// IMatchScorer that fuses tabular ONNX odds with heuristics and optional MiniLM semantic similarity.

/// <summary>
/// Combines ML probability (tabular ONNX) with heuristic score; optionally blends MiniLM sentence similarity into the ML branch.
/// </summary>
public class HybridMatchScorer : IMatchScorer
{
    private readonly HeuristicMatchScorer _heuristic;
    private readonly MlScorer _ml;
    private readonly MlConfig _config;
    private readonly MiniLmService? _miniLm;

    public HybridMatchScorer(
        HeuristicMatchScorer heuristic,
        MlScorer ml,
        MlConfig config,
        MiniLmService? miniLm = null)
    {
        _heuristic = heuristic;
        _ml = ml;
        _config = config;
        _miniLm = miniLm;
    }

    public MatchScoreResult Score(AttributeModel source, AttributeModel target, MatchScoringContext context)
    {
        // Normalize hybrid weights, compute optional MiniLM branch, then blend with heuristic diagnostics.
        var h = _heuristic.Score(source, target, context);
        var mlProb = _ml.PredictProbability(source, target);

        var wH = _config.HybridWeightHeuristic;
        var wM = _config.HybridWeightMl;
        var sum = wH + wM;
        if (sum > 0)
        {
            // Renormalize when config weights do not sum to 1.0 exactly.
            wH /= sum;
            wM /= sum;
        }

        double? minilmCosine = null;
        double? minilmSemantic01 = null;
        var mini = _miniLm?.Engine;
        if (_config.MinilmEnabled && mini is { IsAvailable: true })
        {
            var left = MiniLmPairTextBuilder.BuildLeft(source, context);
            var right = MiniLmPairTextBuilder.BuildRight(target, context);
            var cos = mini.CosineSimilarity(left, right);
            minilmCosine = cos;
            minilmSemantic01 = (cos + 1.0) * 0.5;
        }

        double mlEffective;
        if (mlProb.HasValue && minilmSemantic01.HasValue)
        {
            // Within the ML branch, mix tabular probability with cosine→[0,1] semantic score.
            var wm = Math.Clamp(_config.MinilmHybridWeight, 0.0, 1.0);
            mlEffective = (1.0 - wm) * mlProb.Value + wm * minilmSemantic01.Value;
        }
        else if (mlProb.HasValue)
            mlEffective = mlProb.Value;
        else if (minilmSemantic01.HasValue)
            mlEffective = minilmSemantic01.Value;
        else
            mlEffective = h.FinalScore;

        double final;
        if (mlProb.HasValue || minilmSemantic01.HasValue)
            final = wM * mlEffective + wH * h.FinalScore;
        else
            // No ML signal at all → heuristic-only final.
            final = h.FinalScore;

        final = Math.Clamp(final, 0, 1);

        var diag = new Dictionary<string, object>(h.Diagnostics);
        diag["heuristic_score"] = Math.Round(h.FinalScore, 4);
        if (mlProb.HasValue)
            diag["ml_probability"] = Math.Round(mlProb.Value, 4);
        else
            diag["ml_probability"] = "unavailable";

        if (minilmCosine.HasValue)
        {
            diag["minilm_cosine"] = Math.Round(minilmCosine.Value, 4);
            diag["minilm_semantic_score"] = Math.Round(minilmSemantic01!.Value, 4);
        }
        else if (_config.MinilmEnabled)
            diag["minilm_status"] = mini?.IsAvailable == true ? "skipped" : "unavailable";

        diag["ml_effective"] = Math.Round(mlEffective, 4);
        diag["hybrid_score"] = Math.Round(final, 4);
        diag["threshold"] = _config.Threshold;

        return new MatchScoreResult(final, h.FinalScore, mlProb, diag);
    }
}
