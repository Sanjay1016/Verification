using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Xsl;
using Microsoft.Extensions.Logging;
using QuiptMapping.Domain.Models;

namespace QuiptMapping.Validation;

// Compiles XSLT with XslCompiledTransform and optionally exercises it against sample listing XML.

/// <summary>
/// Validates XSLT using XslCompiledTransform.
/// </summary>
public class XsltValidator : IXsltValidator
{
    /// <summary>XSLT 1.0 namespace — structural check before <see cref="XslCompiledTransform.Load"/>.</summary>
    public const string XsltNamespaceUri = "http://www.w3.org/1999/XSL/Transform";

    private readonly ILogger<XsltValidator> _logger;

    public XsltValidator(ILogger<XsltValidator> logger)
    {
        _logger = logger;
    }

    public ValidationReport Validate(string xslt, string? sampleXml = null)
    {
        // Accumulate human-readable errors while attempting compile + optional transform.
        var errors = new List<string>();
        var xsltCompiles = false;
        var transformSucceeded = false;

        try
        {
            var doc = XDocument.Parse(xslt, LoadOptions.PreserveWhitespace);
            var root = doc.Root;
            if (root == null
                || !string.Equals(root.Name.LocalName, "stylesheet", StringComparison.Ordinal)
                || !string.Equals(root.Name.NamespaceName, XsltNamespaceUri, StringComparison.Ordinal))
            {
                // Fast structural guard before asking the compiler (clear message for authors).
                errors.Add(
                    $"XSLT structure: root must be element 'stylesheet' in namespace '{XsltNamespaceUri}' (XSLT 1.0). " +
                    "Full W3C XSD schema validation is not bundled; compile-time validation via XslCompiledTransform is the primary check.");
                return new ValidationReport
                {
                    XsltCompiles = false,
                    TransformSucceeded = false,
                    Errors = errors
                };
            }

            using var xsltReader = doc.CreateReader();
            var transform = new XslCompiledTransform();
            transform.Load(xsltReader);
            xsltCompiles = true;
            _logger.LogDebug("XSLT compiled successfully");

            if (!string.IsNullOrWhiteSpace(sampleXml))
            {
                try
                {
                    // Run transform into memory to catch runtime XPath/recursion issues.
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
                // No fixture XML: compilation-only success still marks transform as "succeeded".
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
