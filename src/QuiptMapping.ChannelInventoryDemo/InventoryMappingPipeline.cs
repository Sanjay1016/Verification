using System.Text.Json;
using Microsoft.Extensions.Logging;
using QuiptMapping.Adapters;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;
using QuiptMapping.Inference.Diagnostics;
using QuiptMapping.Validation;
using QuiptMapping.XsltGen;

namespace QuiptMapping.ChannelInventoryDemo;

/// <summary>
/// Same steps as the API <c>MappingService</c>: read both specs, run the matcher, build XSLT, check it.
/// Lives inside this demo so "buy" uses the real matcher code, not a shortcut.
/// </summary>
public sealed class InventoryMappingPipeline
{
    private readonly QuiptSpecAdapter _quiptAdapter;
    private readonly ChannelSpecAdapter _channelAdapter;
    private readonly IMappingEngine _mappingEngine;
    private readonly IXsltGenerator _xsltGenerator;
    private readonly IXsltValidator _validator;
    private readonly ILogger<InventoryMappingPipeline> _logger;

    public InventoryMappingPipeline(
        QuiptSpecAdapter quiptAdapter,
        ChannelSpecAdapter channelAdapter,
        IMappingEngine mappingEngine,
        IXsltGenerator xsltGenerator,
        IXsltValidator validator,
        ILogger<InventoryMappingPipeline> logger)
    {
        _quiptAdapter = quiptAdapter;
        _channelAdapter = channelAdapter;
        _mappingEngine = mappingEngine;
        _xsltGenerator = xsltGenerator;
        _validator = validator;
        _logger = logger;
    }

    public (MappingResult Mappings, string Xslt, ValidationReport Validation, IReadOnlyList<string> Warnings) Generate(
        object? quiptSpec,
        string? quiptSpecXml,
        object? channelSpec,
        string? channelSpecXml,
        string? sampleCatalogXml,
        double scoreThreshold = 0.72,
        string? expectedSourceCategoryKey = null,
        string? expectedChannelId = null,
        IReadOnlyList<string>? profileNotes = null)
    {
        // Read the Quipt (hub) side from JSON or XML.
        CategoryModel source;
        CategoryModel target;

        if (quiptSpec != null)
        {
            var json = quiptSpec is JsonElement je ? je.GetRawText() : JsonSerializer.Serialize(quiptSpec);
            source = _quiptAdapter.ParseJson(json);
            _logger.LogInformation("Parsed Quipt spec from JSON: {AttrCount} attributes", source.Attributes.Count);
        }
        else if (!string.IsNullOrWhiteSpace(quiptSpecXml))
        {
            source = _quiptAdapter.ParseXml(quiptSpecXml!);
            _logger.LogInformation("Parsed Quipt spec from XML: {AttrCount} attributes", source.Attributes.Count);
        }
        else
        {
            throw new ArgumentException("Either quiptSpec or quiptSpecXml must be provided");
        }

        // Read the shop/channel side from JSON or XML.
        if (channelSpec != null)
        {
            var json = channelSpec is JsonElement je ? je.GetRawText() : JsonSerializer.Serialize(channelSpec);
            target = _channelAdapter.ParseJson(json);
            _logger.LogInformation("Parsed channel spec from JSON: {AttrCount} attributes", target.Attributes.Count);
        }
        else if (!string.IsNullOrWhiteSpace(channelSpecXml))
        {
            target = _channelAdapter.ParseXml(channelSpecXml!);
            _logger.LogInformation("Parsed channel spec from XML: {AttrCount} attributes", target.Attributes.Count);
        }
        else
        {
            throw new ArgumentException("Either channelSpec or channelSpecXml must be provided");
        }

        // Match fields, write XSLT, test it, and collect plain-English warning lines.
        var mappings = _mappingEngine.ComputeMappings(source, target, scoreThreshold, sampleCatalogXml);
        _logger.LogInformation("Computed {Selected} mappings, {UnmappedSrc} unmapped source, {UnmappedTgt} unmapped required target",
            mappings.Selected.Count, mappings.UnmappedSource.Count, mappings.UnmappedRequiredTarget.Count);

        var xslt = _xsltGenerator.Generate(mappings);
        var validation = _validator.Validate(xslt, sampleCatalogXml);

        var warnings = MappingWarningBuilder.Build(
            source,
            target,
            sampleCatalogXml,
            mappings,
            expectedSourceCategoryKey,
            expectedChannelId,
            profileNotes).ToList();

        return (mappings, xslt, validation, warnings);
    }
}
