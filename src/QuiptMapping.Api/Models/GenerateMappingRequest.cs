using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuiptMapping.Api.Models;

/// <summary>
/// Request body for POST /api/mapping/generate
/// </summary>
public class GenerateMappingRequest
{
    /// <summary>
    /// Quipt spec as JSON object.
    /// </summary>
    [JsonPropertyName("quiptSpec")]
    public JsonElement? QuiptSpec { get; set; }

    /// <summary>
    /// Quipt spec as XML string (alternative to quiptSpec).
    /// </summary>
    [JsonPropertyName("quiptSpecXml")]
    public string? QuiptSpecXml { get; set; }

    /// <summary>
    /// Channel spec as JSON object.
    /// </summary>
    [JsonPropertyName("channelSpec")]
    public JsonElement? ChannelSpec { get; set; }

    /// <summary>
    /// Channel spec as XML string (alternative to channelSpec).
    /// </summary>
    [JsonPropertyName("channelSpecXml")]
    public string? ChannelSpecXml { get; set; }

    /// <summary>
    /// Optional sample Quipt catalog XML for validation.
    /// </summary>
    [JsonPropertyName("sampleCatalogXml")]
    public string? SampleCatalogXml { get; set; }
}
