using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuiptMapping.Inference;

namespace QuiptMapping.Ml;

// Wires ONNX + MiniLM singletons and swaps IMatchScorer implementation based on MlConfig.Mode.

/// <summary>
/// Registers ML components and selects IMatchScorer based on config/ml.json.
/// </summary>
public static class MlServiceCollectionExtensions
{
    public static IServiceCollection AddQuiptMappingMl(
        this IServiceCollection services,
        MlConfig config,
        string contentRootOrBasePath)
    {
        // Shared config + lazily located artifact paths (repo-relative or cwd).
        services.AddSingleton(config);

        var modelPath = ResolveArtifactPath(contentRootOrBasePath, config.ModelPath);
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<MlScorer>>();
            var fe = sp.GetRequiredService<FeatureExtractor>();
            return new MlScorer(logger, fe, modelPath);
        });

        services.AddSingleton<FeatureExtractor>();
        services.AddSingleton<DatasetBuilder>();

        services.AddSingleton(sp =>
        {
            var cfg = sp.GetRequiredService<MlConfig>();
            if (!cfg.MinilmEnabled)
                return new MiniLmService(null);
            // MiniLM is optional: null engine when files missing or load fails.
            var mPath = ResolveArtifactPath(contentRootOrBasePath, cfg.MinilmModelPath);
            var vPath = ResolveArtifactPath(contentRootOrBasePath, cfg.MinilmVocabPath);
            var logger = sp.GetRequiredService<ILogger<MiniLmOnnxEngine>>();
            var engine = MiniLmOnnxEngine.TryCreate(logger, mPath, vPath, cfg.MinilmMaxLength);
            return new MiniLmService(engine);
        });

        services.AddSingleton<IMatchScorer>(sp =>
        {
            var mlCfg = sp.GetRequiredService<MlConfig>();
            if (!mlCfg.Enabled || string.Equals(mlCfg.Mode, "heuristic_only", StringComparison.OrdinalIgnoreCase))
                return sp.GetRequiredService<HeuristicMatchScorer>();

            // ML-only vs hybrid composition over the same underlying tabular + optional MiniLM service.
            var ml = sp.GetRequiredService<MlScorer>();
            var h = sp.GetRequiredService<HeuristicMatchScorer>();
            var miniLm = sp.GetRequiredService<MiniLmService>();

            if (string.Equals(mlCfg.Mode, "ml_only", StringComparison.OrdinalIgnoreCase))
                return new MlOnlyMatchScorer(ml, mlCfg);

            return new HybridMatchScorer(h, ml, mlCfg, miniLm);
        });

        return services;
    }

    private static string ResolveArtifactPath(string basePath, string relative)
    {
        // Accept absolute paths; otherwise probe host-relative, cwd, and base directory for ONNX assets.
        if (Path.IsPathRooted(relative)) return relative;
        var candidates = new[]
        {
            Path.Combine(basePath, relative),
            Path.Combine(Directory.GetCurrentDirectory(), relative),
            Path.Combine(AppContext.BaseDirectory, relative)
        };
        foreach (var p in candidates)
        {
            var full = Path.GetFullPath(p);
            if (File.Exists(full)) return full;
        }
        return Path.GetFullPath(Path.Combine(basePath, relative));
    }
}
