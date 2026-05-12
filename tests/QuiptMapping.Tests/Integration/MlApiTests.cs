using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using QuiptMapping.Api;
using Xunit;

namespace QuiptMapping.Tests.Integration;

public class MlApiTests : IClassFixture<WebApplicationFactory<ApiAssemblyMarker>>
{
    private readonly HttpClient _client;

    public MlApiTests(WebApplicationFactory<ApiAssemblyMarker> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetMlStatus_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/Ml/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.TryGetProperty("modelLoaded", out _));
    }

    [Fact]
    public async Task GetCatalogProfiles_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/catalogprofiles");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, json.ValueKind);
        Assert.True(json.GetArrayLength() >= 6);
    }

    [Fact]
    public async Task PostGenerate_HeuristicFallback_WorksWithoutOnnx()
    {
        var request = new
        {
            quiptSpec = new
            {
                id = "q",
                attributes = new[] { new { key = "RAMSIZE", displayName = "RAM" } }
            },
            channelSpec = new
            {
                id = "c",
                attributes = new[] { new { key = "RAM_Size", displayName = "RAM" } }
            }
        };
        var response = await _client.PostAsJsonAsync("/api/mapping/generate", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("mappings").GetProperty("selected").GetArrayLength() >= 0);
        Assert.True(json.TryGetProperty("warnings", out var w) && w.ValueKind == JsonValueKind.Array);
    }
}
