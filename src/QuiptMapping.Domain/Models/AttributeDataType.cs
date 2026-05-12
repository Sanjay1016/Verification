namespace QuiptMapping.Domain.Models;

// Canonical value kinds used for type compatibility checks during mapping.

/// <summary>
/// Supported data types for attributes in the canonical model.
/// </summary>
public enum AttributeDataType
{
    String,
    Number,
    Bool,
    Date
}
