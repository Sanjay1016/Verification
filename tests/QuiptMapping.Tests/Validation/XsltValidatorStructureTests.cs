using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Validation;
using Xunit;

namespace QuiptMapping.Tests.Validation;

public class XsltValidatorStructureTests
{
    [Fact]
    public void Validate_InvalidRoot_FailsCompile()
    {
        var v = new XsltValidator(NullLogger<XsltValidator>.Instance);
        var bad = """<?xml version="1.0"?><notStylesheet xmlns="http://www.w3.org/1999/XSL/Transform"/>""";
        var r = v.Validate(bad);
        Assert.False(r.XsltCompiles);
        Assert.Contains("stylesheet", string.Join(" ", r.Errors), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_MinimalValidStylesheet_Compiles()
    {
        var v = new XsltValidator(NullLogger<XsltValidator>.Instance);
        var ok = """
            <?xml version="1.0" encoding="utf-8"?>
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:template match="/"><out/></xsl:template>
            </xsl:stylesheet>
            """;
        var r = v.Validate(ok);
        Assert.True(r.XsltCompiles);
        Assert.Empty(r.Errors);
    }
}
