using System.Text.Json;
using QuiptMapping.Api.Models;
using Xunit;

namespace QuiptMapping.Tests.Api;

public class GenerateMappingRequestJsonConverterTests
{
    [Fact]
    public void Deserialize_shorthand_bare_quipt_category_sets_quiptSpec()
    {
        var json = """
            {
              "id": "desktop-pcs",
              "name": "Desktop Computers",
              "attributes": [
                { "key": "RAMSIZE", "displayName": "RAM", "dataType": "number", "required": false }
              ],
              "channelSpec": {
                "id": "179",
                "name": "eBay",
                "attributes": [
                  { "key": "RAM", "displayName": "Memory", "dataType": "string", "required": false }
                ]
              }
            }
            """;
        var req = JsonSerializer.Deserialize<GenerateMappingRequest>(json);
        Assert.NotNull(req);
        Assert.NotNull(req.QuiptSpec);
        Assert.True(req.QuiptSpec.Value.TryGetProperty("id", out var id) && id.GetString() == "desktop-pcs");
        Assert.NotNull(req.ChannelSpec);
        Assert.True(req.ChannelSpec.Value.TryGetProperty("id", out var cid) && cid.GetString() == "179");
    }

    [Fact]
    public void Deserialize_wrapped_quiptSpec_unchanged()
    {
        var json = """
            {
              "quiptSpec": { "id": "a", "name": "A", "attributes": [] },
              "channelSpec": { "id": "b", "name": "B", "attributes": [] }
            }
            """;
        var req = JsonSerializer.Deserialize<GenerateMappingRequest>(json);
        Assert.NotNull(req?.QuiptSpec);
        Assert.Equal("a", req.QuiptSpec.Value.GetProperty("id").GetString());
    }
}
