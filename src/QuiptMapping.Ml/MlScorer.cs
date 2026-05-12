using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;

namespace QuiptMapping.Ml;

// Lazy ONNX Runtime session over FeatureExtractor vectors; swallows load/inference errors as null odds.

/// <summary>
/// Loads ONNX model and returns P(match) for attribute pairs using FeatureExtractor.
/// </summary>
public class MlScorer : IDisposable
{
    private readonly ILogger<MlScorer> _logger;
    private readonly FeatureExtractor _features;
    private readonly string _modelPath;
    private readonly object _lock = new();
    private InferenceSession? _session;

    public MlScorer(ILogger<MlScorer> logger, FeatureExtractor features, string modelPath)
    {
        _logger = logger;
        _features = features;
        _modelPath = modelPath;
    }

    public bool ModelLoaded => _session != null;

    /// <summary>
    /// Returns probability of positive match, or null if model file missing/invalid.
    /// </summary>
    public double? PredictProbability(AttributeModel source, AttributeModel target)
    {
        // Missing weights → caller treats as “ML unavailable”.
        if (!File.Exists(_modelPath))
        {
            _logger.LogDebug("ONNX model not found at {Path}", _modelPath);
            return null;
        }

        try
        {
            EnsureSession();
            if (_session == null) return null;

            // Single-row batch tensor; output tensor layout handled in ExtractPositiveProbability.
            var (vec, _) = _features.Extract(source, target);
            var inputName = _session.InputMetadata.Keys.First();
            var tensor = new DenseTensor<float>(vec, new[] { 1, FeatureExtractor.FeatureCount });
            var inputs = new List<NamedOnnxValue> { NamedOnnxValue.CreateFromTensor(inputName, tensor) };
            using var results = _session.Run(inputs);
            var p = ExtractPositiveProbability(results);
            return Math.Clamp(p, 0, 1);
        }
        // Any ONNX failure is non-fatal for the hybrid engine.
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ML prediction failed");
            return null;
        }
    }

    private static double ExtractPositiveProbability(IReadOnlyList<DisposableNamedOnnxValue> results)
    {
        // Support a few common export shapes:_probs (pos/neg), single logit, or flat vector.
        foreach (var r in results)
        {
            var t = r.AsTensor<float>();
            if (t == null) continue;
            var dims = t.Dimensions.ToArray();
            if (dims.Length == 2 && dims[1] >= 2)
                return t[0, 1];
            if (dims.Length == 2 && dims[1] == 1)
            {
                var v = t[0, 0];
                if (v >= 0 && v <= 1) return v;
                return 1.0 / (1.0 + Math.Exp(-v));
            }
            if (dims.Length == 1 && t.Length == 2)
                return t[1];
        }

        var first = results[0].AsTensor<float>();
        if (first != null && first.Length > 0)
        {
            var len = (int)first.Length;
            var v = len >= 2 ? first[len - 1] : first[0];
            if (v >= 0 && v <= 1) return v;
            return 1.0 / (1.0 + Math.Exp(-v));
        }
        return 0.5;
    }

    private void EnsureSession()
    {
        // Double-checked locking so parallel first calls don't duplicate native sessions.
        if (_session != null) return;
        lock (_lock)
        {
            if (_session != null) return;
            if (!File.Exists(_modelPath)) return;
            _session = new InferenceSession(_modelPath);
            _logger.LogInformation("Loaded ONNX model from {Path}", Path.GetFullPath(_modelPath));
        }
    }

    public void Dispose()
    {
        _session?.Dispose();
        _session = null;
    }
}
