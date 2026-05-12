namespace QuiptMapping.Api.Models;

// Lightweight row returned by GET /api/CatalogProfiles for UI pickers.

public sealed class CatalogProfileSummaryDto
{
    public string ProfileKey { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string SourceCategoryKey { get; init; } = "";
    public string ChannelName { get; init; } = "";
    public string ChannelCategoryKey { get; init; } = "";
    public string QuiptSpecId { get; init; } = "";
    public string ChannelSpecId { get; init; } = "";
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
}
