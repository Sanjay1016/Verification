using QuiptMapping.Domain.Models;

namespace QuiptMapping.Inference;

// Public API for producing MappingResult from two CategoryModel specs.

/// <summary>
/// Computes attribute mapping suggestions between source (Quipt) and target (Channel) specs.
/// </summary>
public interface IMappingEngine
{
    /// <summary>
    /// Computes mapping suggestions from source to target category.
    /// </summary>
    /// <param name="source">Quipt category model.</param>
    /// <param name="target">Channel category model.</param>
    /// <param name="scoreThreshold">Minimum score to auto-select (default 0.72).</param>
    /// <param name="sampleCatalogXml">Optional sample catalog XML for XPath resolution.</param>
    /// <returns>Mapping result with selected mappings, unmapped sources, and unmapped required targets.</returns>
    MappingResult ComputeMappings(CategoryModel source, CategoryModel target, double scoreThreshold = 0.72, string? sampleCatalogXml = null);
}
