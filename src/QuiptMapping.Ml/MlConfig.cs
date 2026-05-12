using System.Text.Json.Serialization;

namespace QuiptMapping.Ml;

// Strongly typed config for ml.json: ONNX paths, hybrid weights, MiniLM toggles, sampling knobs.

/// <summary>
/// ML pipeline configuration (config/ml.json).
/// </summary>
public class MlConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; }

    [JsonPropertyName("mode")]
    public string Mode { get; init; } = "heuristic_only"; // hybrid | ml_only | heuristic_only

    [JsonPropertyName("modelPath")]
    public string ModelPath { get; init; } = "artifacts/ml/model.onnx";

    [JsonPropertyName("threshold")]
    public double Threshold { get; init; } = 0.75;

    [JsonPropertyName("hybridWeightMl")]
    public double HybridWeightMl { get; init; } = 0.7;

    [JsonPropertyName("hybridWeightHeuristic")]
    public double HybridWeightHeuristic { get; init; } = 0.3;

    [JsonPropertyName("maxCandidatesPerTarget")]
    public int MaxCandidatesPerTarget { get; init; } = 5;

    [JsonPropertyName("negativeSamplingPerPositive")]
    public int NegativeSamplingPerPositive { get; init; } = 20;

    [JsonPropertyName("randomSeed")]
    public int RandomSeed { get; init; } = 42;

    [JsonPropertyName("hardNegativeTopK")]
    public int HardNegativeTopK { get; init; } = 3;

    /// <summary>When true, loads MiniLM ONNX (if files exist) and blends semantic cosine into the ML branch of hybrid scoring.</summary>
    [JsonPropertyName("minilmEnabled")]
    public bool MinilmEnabled { get; init; }

    [JsonPropertyName("minilmModelPath")]
    public string MinilmModelPath { get; init; } = "artifacts/minilm_opt2/model.onnx";

    [JsonPropertyName("minilmVocabPath")]
    public string MinilmVocabPath { get; init; } = "artifacts/minilm_opt2/vocab.txt";

    [JsonPropertyName("minilmMaxLength")]
    public int MinilmMaxLength { get; init; } = 128;

    /// <summary>Weight of MiniLM semantic score inside the ML branch when tabular ONNX probability is available (0 = tabular only, 1 = semantic only).</summary>
    [JsonPropertyName("minilmHybridWeight")]
    public double MinilmHybridWeight { get; init; } = 0.45;
}
