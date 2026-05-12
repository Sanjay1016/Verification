using QuiptMapping.Domain.Models;

namespace QuiptMapping.XsltGen;

// Contract for turning MappingResult into executable XSLT text.

/// <summary>
/// Generates XSLT 1.0 stylesheets from mapping results.
/// </summary>
public interface IXsltGenerator
{
    /// <summary>
    /// Generates an XSLT 1.0 stylesheet that transforms Quipt catalog XML to channel listing format.
    /// </summary>
    /// <param name="mappingResult">The mapping result with selected mappings.</param>
    /// <param name="options">Optional generator options (root element, item selector).</param>
    /// <returns>XSLT 1.0 stylesheet as string.</returns>
    string Generate(MappingResult mappingResult, XsltGeneratorOptions? options = null);
}
