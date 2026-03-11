using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Xsl;
using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;

namespace QuiptMapping.Validation;

/// <summary>
/// Validates XSLT using XslCompiledTransform.
/// </summary>
public class XsltValidator : IXsltValidator
{
    private readonly ILogger<XsltValidator> _logger;

    public XsltValidator(ILogger<XsltValidator> logger)
    {
        _logger = logger;
    }

    public ValidationReport Validate(string xslt, string? sampleXml = null)
    {
        var errors = new List<string>();
        var xsltCompiles = false;
        var transformSucceeded = false;

        try
        {
            using var xsltReader = XmlReader.Create(new StringReader(xslt));
            var transform = new XslCompiledTransform();
            transform.Load(xsltReader);
            xsltCompiles = true;
            _logger.LogDebug("XSLT compiled successfully");

            if (!string.IsNullOrWhiteSpace(sampleXml))
            {
                try
                {
                    using var inputReader = XmlReader.Create(new StringReader(sampleXml));
                    using var output = new StringWriter();
                    using var outputWriter = XmlWriter.Create(output, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true });
                    transform.Transform(inputReader, null, outputWriter);
                    transformSucceeded = true;
                    var result = output.ToString();
                    _logger.LogDebug("Transform succeeded, output length: {Length}", result?.Length ?? 0);
                }
                catch (XsltException ex)
                {
                    errors.Add($"Transform error: {ex.Message}");
                    _logger.LogWarning(ex, "XSLT transform failed");
                }
            }
            else
            {
                transformSucceeded = true; // No sample to transform - consider success
            }
        }
        catch (XsltException ex)
        {
            errors.Add($"XSLT compile error: {ex.Message}");
            _logger.LogWarning(ex, "XSLT compilation failed");
        }
        catch (XmlException ex)
        {
            errors.Add($"XML error: {ex.Message}");
            _logger.LogWarning(ex, "Invalid XSLT XML");
        }
        catch (Exception ex)
        {
            errors.Add($"Unexpected error: {ex.Message}");
            _logger.LogError(ex, "Unexpected validation error");
        }

        return new ValidationReport
        {
            XsltCompiles = xsltCompiles,
            TransformSucceeded = transformSucceeded,
            Errors = errors
        };
    }
}
