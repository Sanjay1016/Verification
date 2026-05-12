using System.Text.Json;
using System.Text.Json.Serialization;
using QuiptMapping.Api.Serialization;

namespace QuiptMapping.Api.Models;

// POST /api/Mapping/generate body: dual specs, optional samples, profile key, and inference hints.

/// <summary>
/// Request body for POST /api/mapping/generate
/// </summary>
[JsonConverter(typeof(GenerateMappingRequestJsonConverter))]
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

    /// <summary>
    /// When set, server loads quiptSpec, channelSpec, and sampleCatalogXml from <c>config/catalog_profiles.json</c>
    /// (desktops_amazon, laptops_ebay, etc.). Inline specs are ignored if this is set.
    /// </summary>
    [JsonPropertyName("catalogProfileKey")]
    public string? CatalogProfileKey { get; set; }

    /// <summary>
    /// Optional hint (desktops | laptops | smartphones) for mismatch warnings against sample XML heuristics.
    /// </summary>
    [JsonPropertyName("expectedSourceCategoryKey")]
    public string? ExpectedSourceCategoryKey { get; set; }

    /// <summary>
    /// Optional channel id expected in channelSpec for mismatch warnings (e.g. eBay browse node id).
    /// </summary>
    [JsonPropertyName("expectedChannelId")]
    public string? ExpectedChannelId { get; set; }

    /// <summary>
    /// Optional channel-spec fallback mode when channelSpec/channelSpecXml are omitted.
    /// Supported values: <c>template-first</c> (default behavior for missing channelSpec), <c>off</c>.
    /// </summary>
    [JsonPropertyName("inferenceMode")]
    public string? InferenceMode { get; set; }

    /// <summary>
    /// Optional marketplace/channel hint for template inference (e.g. <c>amazon</c>, <c>ebay</c>).
    /// </summary>
    [JsonPropertyName("marketplaceHint")]
    public string? MarketplaceHint { get; set; }
}
