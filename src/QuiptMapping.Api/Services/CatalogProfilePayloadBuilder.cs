using System.Text.Json;
using QuiptMapping.Api.Models;

namespace QuiptMapping.Api.Services;

// Turns a catalogProfiles registry entry into a concrete GenerateMappingRequest for clients.

/// <summary>
/// Expands a catalog profile key into a <see cref="GenerateMappingRequest"/> with specs and sample XML.
/// </summary>
public static class CatalogProfilePayloadBuilder
{
    public static GenerateMappingRequest Build(string profileKey, CatalogProfileRegistry registry)
    {
        // Read three linked assets (Quipt JSON, channel JSON, sample XML) as JsonElements on the request.
        if (!registry.TryGet(profileKey, out var p))
            throw new ArgumentException($"Unknown catalogProfileKey: {profileKey}");

        var quiptJson = registry.ReadAllText(p.QuiptSpecRelativePath);
        var channelJson = registry.ReadAllText(p.ChannelSpecRelativePath);
        var xml = registry.ReadAllText(p.SampleXmlRelativePath);

        using var qDoc = JsonDocument.Parse(quiptJson);
        using var cDoc = JsonDocument.Parse(channelJson);

        return new GenerateMappingRequest
        {
            CatalogProfileKey = profileKey,
            QuiptSpec = qDoc.RootElement.Clone(),
            ChannelSpec = cDoc.RootElement.Clone(),
            SampleCatalogXml = xml,
            ExpectedSourceCategoryKey = p.SourceCategoryKey,
            ExpectedChannelId = p.ChannelSpecId,
        };
    }
}
