using System.Text;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;

namespace QuiptMapping.Ml;

// Canonical string templates for MiniLM sentence input (must stay aligned with training CSV prep).

/// <summary>
/// Builds left/right sentences aligned with the data-prep training templates
/// (<c>scripts/04_generate_training_pairs.py</c>) so MiniLM ONNX sees the same style of text as Colab training.
/// </summary>
public static class MiniLmPairTextBuilder
{
    public static string BuildLeft(AttributeModel source, MatchScoringContext context)
    {
        var category = context.SourceCategory?.Id ?? context.CategoryId ?? "";
        var name = source.DisplayName ?? "";
        var type = source.DataType.ToString().ToLowerInvariant();
        var sb = new StringBuilder(256);
        sb.Append("Source: Quipt | Category: ").Append(category);
        sb.Append(" | Attribute code: ").Append(source.Key);
        sb.Append(" | Attribute name: ").Append(name);
        sb.Append(" | Sample value: ");
        sb.Append(" | Type: ").Append(type);
        return sb.Length == 0 ? " " : sb.ToString();
    }

    public static string BuildRight(AttributeModel target, MatchScoringContext context)
    {
        var channel = context.ChannelId ?? context.TargetCategory?.Id ?? "";
        var cat = context.TargetCategory?.Name ?? context.TargetCategory?.Id ?? "";
        // Align with training CSV `target_name` (channel attribute id / key).
        var attr = target.Key;
        var req = target.Required.ToString().ToLowerInvariant();
        var type = target.DataType.ToString().ToLowerInvariant();
        var desc = target.DisplayName ?? "";
        var sb = new StringBuilder(320);
        sb.Append("Source: ").Append(channel);
        sb.Append(" | Category: ").Append(cat);
        sb.Append(" | Attribute: ").Append(attr);
        sb.Append(" | Required: ").Append(req);
        sb.Append(" | Type: ").Append(type);
        sb.Append(" | Description: ").Append(desc);
        return sb.Length == 0 ? " " : sb.ToString();
    }
}
