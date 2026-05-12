using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using QuiptMapping.Api;
using Xunit;

namespace QuiptMapping.Tests.Integration;

public class TemplateFirstInferenceIntegrationTests
{
    [Fact]
    public async Task PostGenerate_WithoutChannelSpec_InfersTemplateFromProfiles()
    {
        await using var factory = new WebApplicationFactory<ApiAssemblyMarker>();
        var client = factory.CreateClient();

        var request = new
        {
            quiptSpec = new
            {
                id = "desktop-pcs",
                name = "Desktop Computers",
                attributes = new object[]
                {
                    new { key = "RAMSIZE", displayName = "RAM Size (GB)", dataType = "number", required = false },
                    new { key = "GENERICCOLOR", displayName = "Color - Generic", dataType = "string", required = false },
                    new { key = "HDSIZE", displayName = "Hard Drive Size (GB)", dataType = "number", required = false }
                }
            },
            sampleCatalogXml = "<ArrayOfInventoryVirtualResult xmlns=\"http://schemas.quipt.com/api\" xmlns:a=\"http://schemas.microsoft.com/2003/10/Serialization/Arrays\"><InventoryVirtualResult><Catalog><Attributes><Attribute><Code>RAMSIZE</Code><Value><a:string>16</a:string></Value></Attribute><Attribute><Code>GENERICCOLOR</Code><Value><a:string>Black</a:string></Value></Attribute><Attribute><Code>HDSIZE</Code><Value><a:string>512</a:string></Value></Attribute></Attributes></Catalog></InventoryVirtualResult></ArrayOfInventoryVirtualResult>",
            inferenceMode = "template-first",
            marketplaceHint = "ebay"
        };

        var response = await client.PostAsJsonAsync("/api/Mapping/generate", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.TryGetProperty("mappings", out var mappings));
        Assert.True(mappings.TryGetProperty("selected", out var selected));
        Assert.True(selected.ValueKind == JsonValueKind.Array);
        Assert.True(json.TryGetProperty("xslt", out var xslt));
        Assert.False(string.IsNullOrWhiteSpace(xslt.GetString()));
        Assert.True(json.TryGetProperty("validation", out var validation));
        Assert.True(validation.GetProperty("xsltCompiles").GetBoolean());
        Assert.True(validation.GetProperty("transformSucceeded").GetBoolean());

        var inference = json.GetProperty("inference");
        Assert.True(inference.GetProperty("inferredChannelSpec").GetBoolean());
        Assert.Equal("template-first", inference.GetProperty("strategy").GetString());
        Assert.Contains("ebay", inference.GetProperty("catalogProfileKey").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PostGenerate_WithInferenceOffAndNoChannelSpec_ReturnsBadRequest()
    {
        await using var factory = new WebApplicationFactory<ApiAssemblyMarker>();
        var client = factory.CreateClient();

        var request = new
        {
            quiptSpec = new
            {
                id = "desktop-pcs",
                name = "Desktop Computers",
                attributes = new object[]
                {
                    new { key = "RAMSIZE", displayName = "RAM Size (GB)", dataType = "number", required = false }
                }
            },
            inferenceMode = "off"
        };

        var response = await client.PostAsJsonAsync("/api/Mapping/generate", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
