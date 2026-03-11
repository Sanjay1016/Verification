namespace QuiptMapping.Domain.Models;

/// <summary>
/// Represents a product category with its attributes.
/// </summary>
public class CategoryModel
{
    /// <summary>
    /// Category identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Human-readable category name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// List of attributes defined for this category.
    /// </summary>
    public required IReadOnlyList<AttributeModel> Attributes { get; init; }
}
