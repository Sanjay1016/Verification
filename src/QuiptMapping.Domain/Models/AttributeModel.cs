namespace QuiptMapping.Domain.Models;

// DTO: one mappable attribute (key, type, optionality, allowed values) in a category spec.

/// <summary>
/// Represents an attribute in a category specification.
/// </summary>
public class AttributeModel
{
    /// <summary>
    /// Unique key used for mapping (e.g., "SCRNSIZE", "screen_size").
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Human-readable display name.
    /// </summary>
    public string? DisplayName { get; init; }

    /// <summary>
    /// Data type of the attribute.
    /// </summary>
    public AttributeDataType DataType { get; init; } = AttributeDataType.String;

    /// <summary>
    /// Whether this attribute is required for valid listings.
    /// </summary>
    public bool Required { get; init; }

    /// <summary>
    /// Optional enum values if the attribute has a fixed set of allowed values.
    /// </summary>
    public IReadOnlyList<string>? EnumValues { get; init; }

    /// <summary>
    /// Optional unit (e.g., "GB", "inches", "pixels").
    /// </summary>
    public string? Unit { get; init; }
}
