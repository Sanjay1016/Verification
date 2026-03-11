using QuiptMapping.Domain.Models;

namespace QuiptMapping.Adapters;

/// <summary>
/// Parses a spec (JSON or XML) into a canonical CategoryModel.
/// </summary>
public interface ISpecAdapter
{
    /// <summary>
    /// Parses the given JSON string into a CategoryModel.
    /// </summary>
    CategoryModel ParseJson(string json);

    /// <summary>
    /// Parses the given XML string into a CategoryModel.
    /// </summary>
    CategoryModel ParseXml(string xml);
}
