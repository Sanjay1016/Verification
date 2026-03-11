using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuiptMapping.Inference.Compatibility;
using QuiptMapping.Inference.Config;
using QuiptMapping.Inference.Normalization;
using QuiptMapping.Inference.Scoring;
using QuiptMapping.Inference.XPath;

namespace QuiptMapping.Inference;

/// <summary>
/// DI registration for Inference services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Resolves config file path trying multiple locations.
    /// </summary>
    public static string? ResolveConfigPath(string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "config", fileName),
            Path.Combine(AppContext.BaseDirectory, "config", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "config", fileName)
        };
        foreach (var p in candidates)
        {
            var full = Path.GetFullPath(p);
            if (File.Exists(full)) return full;
        }
        return null;
    }

    /// <summary>
    /// Adds Inference services (NormalizationPipeline, WeightedScorer, CompatibilityChecker, XPathResolver, MappingEngine).
    /// </summary>
    public static IServiceCollection AddInferenceServices(this IServiceCollection services, MappingEngineOptions? options = null)
    {
        options ??= new MappingEngineOptions();

        var synonymsPath = options.SynonymsConfigPath ?? ResolveConfigPath("synonyms.json");
        var abbrPath = options.AbbreviationsConfigPath ?? ResolveConfigPath("abbreviations.json");

        var synonyms = synonymsPath != null && File.Exists(synonymsPath)
            ? SynonymDictionary.LoadFromFile(synonymsPath)
            : SynonymDictionary.Empty;

        var abbreviations = abbrPath != null && File.Exists(abbrPath)
            ? AbbreviationDictionary.LoadFromFile(abbrPath)
            : AbbreviationDictionary.Empty;

        services.AddSingleton(synonyms);
        services.AddSingleton(abbreviations);
        services.AddSingleton<NormalizationPipeline>();
        services.AddSingleton<WeightedScorer>();
        services.AddSingleton<CompatibilityChecker>();
        services.AddSingleton<XPathResolver>();
        services.AddScoped<IMappingEngine, MappingEngine>();

        return services;
    }
}
