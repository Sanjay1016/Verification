using System.Text.Json;

namespace QuiptMapping.Ml;

// Loads ml.json and applies QUIPTMAPPING_MODE / host configuration overrides.

/// <summary>
/// Loads ml.json and applies QUIPTMAPPING_MODE environment override (benchmark / CLI).
/// </summary>
public static class MlConfigLoader
{
    /// <summary>
    /// Environment variable: heuristic_only | ml_only | hybrid (overrides config/ml.json mode when set).
    /// </summary>
    public const string ModeEnvironmentVariable = "QUIPTMAPPING_MODE";

    /// <summary>
    /// Reads config/ml.json from content root, then applies <see cref="ApplyEnvironmentOverride"/>.
    /// </summary>
    public static MlConfig LoadFromContentRoot(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "config", "ml.json");
        if (!File.Exists(path))
        {
            // Missing file → ML off unless env forces otherwise.
            return ApplyEnvironmentOverride(new MlConfig { Enabled = false, Mode = "heuristic_only" });
        }

        var json = File.ReadAllText(path);
        var cfg = JsonSerializer.Deserialize<MlConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                  ?? new MlConfig();
        return ApplyEnvironmentOverride(cfg);
    }

    /// <summary>
    /// If <see cref="ModeEnvironmentVariable"/> is set to heuristic_only, ml_only, or hybrid, overrides mode
    /// and sets Enabled=true for ML modes so ONNX path is used when a model exists.
    /// OS environment wins; if unset, <paramref name="configurationModeFallback"/> is used (e.g. host configuration in tests).
    /// </summary>
    public static MlConfig ApplyEnvironmentOverride(MlConfig baseConfig, string? configurationModeFallback = null)
    {
        var env = Environment.GetEnvironmentVariable(ModeEnvironmentVariable)?.Trim();
        var effective = !string.IsNullOrEmpty(env) ? env : configurationModeFallback?.Trim();
        if (string.IsNullOrEmpty(effective)) return baseConfig;

        // Only three coarse modes are recognized; everything else preserves file config.
        var m = effective.ToLowerInvariant();
        if (m is not ("heuristic_only" or "ml_only" or "hybrid")) return baseConfig;

        // heuristic_only keeps tabular ML off; other modes imply enabled=true for DI wiring.
        var enabled = !string.Equals(m, "heuristic_only", StringComparison.OrdinalIgnoreCase);
        return new MlConfig
        {
            Enabled = enabled,
            Mode = m,
            ModelPath = baseConfig.ModelPath,
            Threshold = baseConfig.Threshold,
            HybridWeightMl = baseConfig.HybridWeightMl,
            HybridWeightHeuristic = baseConfig.HybridWeightHeuristic,
            MaxCandidatesPerTarget = baseConfig.MaxCandidatesPerTarget,
            NegativeSamplingPerPositive = baseConfig.NegativeSamplingPerPositive,
            RandomSeed = baseConfig.RandomSeed,
            HardNegativeTopK = baseConfig.HardNegativeTopK,
            MinilmEnabled = baseConfig.MinilmEnabled,
            MinilmModelPath = baseConfig.MinilmModelPath,
            MinilmVocabPath = baseConfig.MinilmVocabPath,
            MinilmMaxLength = baseConfig.MinilmMaxLength,
            MinilmHybridWeight = baseConfig.MinilmHybridWeight,
        };
    }
}
