using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using QuiptMapping.Api;
using Xunit;

namespace QuiptMapping.Tests.Integration;

public class MappingApiTests : IClassFixture<WebApplicationFactory<ApiAssemblyMarker>>
{
    private readonly HttpClient _client;

    public MappingApiTests(WebApplicationFactory<ApiAssemblyMarker> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PostGenerate_WithValidRequest_ReturnsOk()
    {
        var request = new
        {
            quiptSpec = new
            {
                id = "test",
                name = "Test",
                attributes = new[]
                {
                    new { key = "SCRNSIZE", displayName = "Screen Size", dataType = "string" },
                    new { key = "RAMSIZE", displayName = "RAM Size", dataType = "string" }
                }
            },
            channelSpec = new
            {
                id = "ch1",
                name = "Channel",
                attributes = new[]
                {
                    new { key = "Screen_Size", displayName = "Screen Size", dataType = "string" },
                    new { key = "RAM_Size", displayName = "RAM Size", dataType = "string" }
                }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/mapping/generate", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(content.TryGetProperty("xslt", out var xslt));
        Assert.True(xslt.GetString()?.Length > 0);
        Assert.Contains("xsl:stylesheet", xslt.GetString()!);
    }

    [Fact]
    public async Task PostGenerate_WithSampleXml_ProducesValidXsltThatTransforms()
    {
        var sampleXml = """
            <ArrayOfInventoryVirtualResult xmlns="http://schemas.quipt.com/api" xmlns:a="http://schemas.microsoft.com/2003/10/Serialization/Arrays">
              <InventoryVirtualResult>
                <Catalog>
                  <Attributes>
                    <Attribute><Code>RAMSIZE</Code><Value><a:string>16</a:string></Value></Attribute>
                    <Attribute><Code>GENERICCOLOR</Code><Value><a:string>Black</a:string></Value></Attribute>
                    <Attribute><Code>HDSIZE</Code><Value><a:string>256</a:string></Value></Attribute>
                  </Attributes>
                </Catalog>
              </InventoryVirtualResult>
            </ArrayOfInventoryVirtualResult>
            """;

        var request = new
        {
            quiptSpec = new
            {
                id = "q",
                attributes = new[]
                {
                    new { key = "RAMSIZE" },
                    new { key = "GENERICCOLOR" },
                    new { key = "HDSIZE" }
                }
            },
            channelSpec = new
            {
                id = "c",
                attributes = new[]
                {
                    new { key = "RAM_Size" },
                    new { key = "Color" },
                    new { key = "Hard_Drive_Capacity" }
                }
            },
            sampleCatalogXml = sampleXml
        };

        var response = await _client.PostAsJsonAsync("/api/mapping/generate", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var xslt = json.GetProperty("xslt").GetString()!;
        var validation = json.GetProperty("validation");

        var errors = validation.TryGetProperty("errors", out var errArr) ? string.Join("; ", errArr.EnumerateArray().Select(e => e.GetString())) : "";
        Assert.True(validation.GetProperty("xsltCompiles").GetBoolean(), $"XSLT should compile. Errors: {errors}");
        Assert.True(validation.GetProperty("transformSucceeded").GetBoolean(), $"Transform should succeed. Errors: {errors}");

        var mappings = json.GetProperty("mappings").GetProperty("selected");
        Assert.True(mappings.GetArrayLength() >= 1, "Should have at least 1 mapping (e.g. RAM_Size->RAMSIZE)");
    }

    [Fact]
    public async Task PostGenerate_WithoutQuiptSpec_ReturnsBadRequest()
    {
        var request = new { channelSpec = new { id = "c", attributes = Array.Empty<object>() } };
        var response = await _client.PostAsJsonAsync("/api/mapping/generate", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostGenerate_WithRicherSpec_ReturnsExpectedMappingsAndRationale()
    {
        var request = new
        {
            quiptSpec = new
            {
                id = "q",
                name = "Quipt",
                attributes = new object[]
                {
                    new { key = "SCRNSIZE", displayName = "Screen Size", dataType = "number", required = false },
                    new { key = "GENERICCOLOR", displayName = "Color", dataType = "string", required = false },
                    new { key = "RAMSIZE", displayName = "RAM Size", dataType = "number", required = true },
                    new { key = "HDSIZE", displayName = "Hard Drive Size", dataType = "number", required = true },
                    new { key = "CPUNUM", displayName = "Processor", dataType = "string", required = true },
                    new { key = "MODELNBR", displayName = "Model Number", dataType = "string", required = false },
                    new { key = "GPUMODEL", displayName = "GPU Model", dataType = "string", required = false },
                    new { key = "BRAND", displayName = "Brand", dataType = "string", required = false }
                }
            },
            channelSpec = new
            {
                id = "c",
                name = "Channel",
                attributes = new object[]
                {
                    new { key = "Screen_Size", displayName = "Screen Size", dataType = "string", required = false },
                    new { key = "Color", displayName = "Color", dataType = "string", required = false },
                    new { key = "RAM_Size", displayName = "RAM Size", dataType = "string", required = true },
                    new { key = "Hard_Drive_Capacity", displayName = "Hard Drive Capacity", dataType = "string", required = true },
                    new { key = "Processor", displayName = "Processor", dataType = "string", required = true },
                    new { key = "Model", displayName = "Model", dataType = "string", required = false },
                    new { key = "GPU", displayName = "GPU", dataType = "string", required = false },
                    new { key = "Brand", displayName = "Brand", dataType = "string", required = true }
                }
            },
            sampleCatalogXml = "<ArrayOfInventoryVirtualResult xmlns=\"http://schemas.quipt.com/api\" xmlns:a=\"http://schemas.microsoft.com/2003/10/Serialization/Arrays\"><InventoryVirtualResult><Catalog><Attributes><Attribute><Code>SCRNSIZE</Code><Value><a:string>24</a:string></Value></Attribute><Attribute><Code>GENERICCOLOR</Code><Value><a:string>Black</a:string></Value></Attribute><Attribute><Code>RAMSIZE</Code><Value><a:string>16</a:string></Value></Attribute><Attribute><Code>HDSIZE</Code><Value><a:string>512</a:string></Value></Attribute><Attribute><Code>CPUNUM</Code><Value><a:string>i7</a:string></Value></Attribute><Attribute><Code>MODELNBR</Code><Value><a:string>X1</a:string></Value></Attribute><Attribute><Code>GPUMODEL</Code><Value><a:string>RTX</a:string></Value></Attribute><Attribute><Code>BRAND</Code><Value><a:string>Dell</a:string></Value></Attribute></Attributes></Catalog></InventoryVirtualResult></ArrayOfInventoryVirtualResult>"
        };

        var response = await _client.PostAsJsonAsync("/api/mapping/generate", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var mappings = json.GetProperty("mappings");
        var selected = mappings.GetProperty("selected");
        var unmappedRequired = mappings.GetProperty("unmappedRequiredTarget");

        Assert.True(selected.GetArrayLength() >= 5, "Should have at least 5 mappings for 10+ attrs spec");

        var firstSelected = selected[0];
        Assert.True(firstSelected.TryGetProperty("rationale", out var rationale) && rationale.GetString()!.Length > 0,
            "Rationale should contain component breakdown");
        Assert.True(firstSelected.TryGetProperty("diagnostics", out var diag) && diag.ValueKind == JsonValueKind.Object,
            "Diagnostics should be present");

        var validation = json.GetProperty("validation");
        Assert.True(validation.GetProperty("xsltCompiles").GetBoolean(), "XSLT should compile");
        Assert.True(validation.GetProperty("transformSucceeded").GetBoolean(), "Transform should succeed");
    }

    [Fact]
    public async Task GetHealth_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("healthy", json.GetProperty("status").GetString());
    }
}
