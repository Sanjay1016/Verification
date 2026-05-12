using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using QuiptMapping.Api;
using QuiptMapping.Ml;
using Xunit;

namespace QuiptMapping.Tests.Integration;

/// <summary>
/// Runs only when <c>artifacts/ml/model.onnx</c> exists at the repository root; otherwise skipped (not failed).
/// Uses host configuration to force hybrid mode so diagnostics are deterministic without mutating process env.
/// </summary>
public class MappingMlOnnxIntegrationTests
{
    [SkippableFact]
    public async Task PostGenerate_WithOnnxModel_IncludesMlAndHybridDiagnostics()
    {
        var onnxPath = Path.Combine(FindRepositoryRoot(), "artifacts", "ml", "model.onnx");
        Skip.IfNot(File.Exists(onnxPath),
            $"SKIP: model.onnx not found at {onnxPath}. Train with .\\run.ps1 train or copy the model; integration test requires ONNX.");

        var osMode = Environment.GetEnvironmentVariable(MlConfigLoader.ModeEnvironmentVariable)?.Trim();
        Skip.If(
            string.Equals(osMode, "heuristic_only", StringComparison.OrdinalIgnoreCase),
            "SKIP: QUIPTMAPPING_MODE=heuristic_only is set; ONNX ML diagnostics test needs hybrid/ml_only or unset env (OS env overrides host config).");

        await using var factory = new WebApplicationFactory<ApiAssemblyMarker>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [MlConfigLoader.ModeEnvironmentVariable] = "hybrid"
                });
            });
        });

        var request = new
        {
            quiptSpec = new
            {
                id = "q",
                name = "Quipt",
                attributes = new object[]
                {
                    new { key = "SCRNSIZE", displayName = "Screen Size", dataType = "number", required = false },
                    new { key = "RAMSIZE", displayName = "RAM Size", dataType = "number", required = true },
                    new { key = "HDSIZE", displayName = "Hard Drive Size", dataType = "number", required = true }
                }
            },
            channelSpec = new
            {
                id = "c",
                name = "Channel",
                attributes = new object[]
                {
                    new { key = "Screen_Size", displayName = "Screen Size", dataType = "string", required = false },
                    new { key = "RAM_Size", displayName = "RAM Size", dataType = "string", required = true },
                    new { key = "Hard_Drive_Capacity", displayName = "Hard Drive Capacity", dataType = "string", required = true }
                }
            },
            sampleCatalogXml = "<ArrayOfInventoryVirtualResult xmlns=\"http://schemas.quipt.com/api\" xmlns:a=\"http://schemas.microsoft.com/2003/10/Serialization/Arrays\"><InventoryVirtualResult><Catalog><Attributes><Attribute><Code>SCRNSIZE</Code><Value><a:string>24</a:string></Value></Attribute><Attribute><Code>RAMSIZE</Code><Value><a:string>16</a:string></Value></Attribute><Attribute><Code>HDSIZE</Code><Value><a:string>512</a:string></Value></Attribute></Attributes></Catalog></InventoryVirtualResult></ArrayOfInventoryVirtualResult>"
        };

        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/Mapping/generate", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var selected = json.GetProperty("mappings").GetProperty("selected");
        Assert.True(selected.GetArrayLength() >= 1, "Expected at least one selected mapping");

        var foundNumericMl = false;
        var foundHybrid = false;
        foreach (var m in selected.EnumerateArray())
        {
            if (!m.TryGetProperty("diagnostics", out var diag) || diag.ValueKind != JsonValueKind.Object)
                continue;
            if (diag.TryGetProperty("ml_probability", out var mlProb) && mlProb.ValueKind == JsonValueKind.Number)
                foundNumericMl = true;
            if (diag.TryGetProperty("hybrid_score", out var hyb) && hyb.ValueKind == JsonValueKind.Number)
                foundHybrid = true;
            if (foundNumericMl && foundHybrid) break;
        }

        Assert.True(foundNumericMl, "Expected at least one numeric diagnostics.ml_probability (model inference ran).");
        Assert.True(foundHybrid, "Expected numeric hybrid_score in diagnostics when mode is hybrid.");
    }

    private static string FindRepositoryRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 16; i++)
        {
            if (File.Exists(Path.Combine(dir, "QuiptMapping.sln"))) return dir;
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        return Directory.GetCurrentDirectory();
    }
}
