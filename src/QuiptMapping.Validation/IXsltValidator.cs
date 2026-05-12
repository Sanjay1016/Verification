using QuiptMapping.Domain.Models;

namespace QuiptMapping.Validation;

// Abstraction over XslCompiledTransform checks used by MappingService.

/// <summary>
/// Validates XSLT: compiles and optionally runs transform against sample XML.
/// </summary>
public interface IXsltValidator
{
    /// <summary>
    /// Validates the XSLT and optionally runs it against sample XML.
    /// </summary>
    /// <param name="xslt">XSLT stylesheet content.</param>
    /// <param name="sampleXml">Optional sample input XML to run transform against.</param>
    /// <returns>Validation report with compile status, transform status, and any errors.</returns>
    ValidationReport Validate(string xslt, string? sampleXml = null);
}
