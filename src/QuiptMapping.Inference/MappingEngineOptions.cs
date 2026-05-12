namespace QuiptMapping.Inference;

// File paths for optional synonym/abbreviation dictionaries consumed by normalization.

/// <summary>
/// Configurable options for the mapping engine.
/// </summary>
public class MappingEngineOptions
{
    /// <summary>
    /// Path to synonyms.json. If null or file not found, uses empty dictionary.
    /// </summary>
    public string? SynonymsConfigPath { get; init; }

    /// <summary>
    /// Path to abbreviations.json. If null or file not found, uses empty dictionary.
    /// </summary>
    public string? AbbreviationsConfigPath { get; init; }
}
