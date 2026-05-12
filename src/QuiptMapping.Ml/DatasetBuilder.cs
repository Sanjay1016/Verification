using System.Globalization;
using System.Text.Json;
using QuiptMapping.Domain.Models;
using QuiptMapping.Inference;

namespace QuiptMapping.Ml;

// Synthesizes training CSV rows: gold positives plus random + hard-negative distractors per target.

/// <summary>
/// Builds dataset.csv from gold mapping files with negative sampling.
/// </summary>
public class DatasetBuilder
{
    private readonly FeatureExtractor _features;
    private readonly HeuristicMatchScorer _heuristic;

    public DatasetBuilder(FeatureExtractor features, HeuristicMatchScorer heuristic)
    {
        _features = features;
        _heuristic = heuristic;
    }

    public void Build(
        IReadOnlyList<GoldMappingFile> goldFiles,
        CategoryModel sourceSpec,
        CategoryModel targetSpec,
        string outputCsvPath,
        MlConfig mlConfig,
        bool appendIfExists = false)
    {
        // Ensure output folder exists; accumulate in-memory rows before one streaming write pass.
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputCsvPath))!);

        var rng = new Random(mlConfig.RandomSeed);
        var rows = new List<string[]>();
        var header = new[]
        {
            "categoryId", "channelId",
            "sourceKey", "sourceDisplayName", "sourceType", "sourceRequired", "sourceUnit",
            "targetKey", "targetDisplayName", "targetType", "targetRequired", "targetUnit"
        }.Concat(FeatureExtractor.FeatureNames).Concat(new[] { "label" }).ToArray();

        foreach (var gold in goldFiles)
        {
            var srcByKey = sourceSpec.Attributes.ToDictionary(a => a.Key, StringComparer.OrdinalIgnoreCase);
            var tgtByKey = targetSpec.Attributes.ToDictionary(a => a.Key, StringComparer.OrdinalIgnoreCase);

            foreach (var (targetKey, sourceKey) in gold.Mappings)
            {
                if (!srcByKey.TryGetValue(sourceKey, out var posSrc) || !tgtByKey.TryGetValue(targetKey, out var posTgt))
                    continue;

                // Positive example then sampled negatives around the same target column.
                rows.Add(BuildRow(gold.CategoryId, gold.ChannelId, posSrc, posTgt, "1"));

                var wrongSources = sourceSpec.Attributes
                    .Where(a => !string.Equals(a.Key, sourceKey, StringComparison.OrdinalIgnoreCase))
                    .Select(a => a.Key)
                    .ToList();

                var negatives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // Random negatives (deterministic shuffle)
                var nRand = Math.Min(mlConfig.NegativeSamplingPerPositive, wrongSources.Count);
                var shuffled = wrongSources.OrderBy(_ => rng.Next()).Take(nRand).ToList();
                foreach (var pick in shuffled)
                    negatives.Add(pick);

                // Hard negatives: top heuristic scores that are not the true source
                var scored = wrongSources
                    .Where(sk => srcByKey.ContainsKey(sk))
                    .Select(sk => (Src: srcByKey[sk], Sk: sk, Score: _heuristic.Score(srcByKey[sk], posTgt, new MatchScoringContext()).FinalScore))
                    .OrderByDescending(x => x.Score)
                    .Take(mlConfig.HardNegativeTopK)
                    .Select(x => x.Sk)
                    .ToList();

                foreach (var hk in scored)
                    negatives.Add(hk);

                foreach (var nsk in negatives)
                {
                    if (!srcByKey.TryGetValue(nsk, out var negSrc)) continue;
                    rows.Add(BuildRow(gold.CategoryId, gold.ChannelId, negSrc, posTgt, "0"));
                }
            }
        }

        var append = appendIfExists && File.Exists(outputCsvPath) && new FileInfo(outputCsvPath).Length > 0;
        using var writer = new StreamWriter(outputCsvPath, append);
        if (!append)
            writer.WriteLine(string.Join(",", header.Select(EscapeCsv)));
        // Emit all buffered rows after optional header.
        foreach (var row in rows)
            writer.WriteLine(string.Join(",", row.Select(EscapeCsv)));
    }

    private string[] BuildRow(string categoryId, string channelId, AttributeModel src, AttributeModel tgt, string label)
    {
        var (vec, _) = _features.Extract(src, tgt);
        var baseCols = new[]
        {
            categoryId,
            channelId,
            src.Key,
            src.DisplayName ?? "",
            src.DataType.ToString(),
            src.Required ? "1" : "0",
            src.Unit ?? "",
            tgt.Key,
            tgt.DisplayName ?? "",
            tgt.DataType.ToString(),
            tgt.Required ? "1" : "0",
            tgt.Unit ?? ""
        };
        return baseCols.Concat(vec.Select(v => v.ToString(CultureInfo.InvariantCulture))).Concat(new[] { label }).ToArray();
    }

    private static string EscapeCsv(string s)
    {
        if (s.Contains(',') || s.Contains('"'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    public static List<GoldMappingFile> LoadGoldFile(string path)
    {
        // Thin JSON envelope: categoryId, channelId, mappings object map.
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var categoryId = root.TryGetProperty("categoryId", out var c) ? c.GetString() ?? "" : "";
        var channelId = root.TryGetProperty("channelId", out var ch) ? ch.GetString() ?? "" : "";
        var mappings = root.GetProperty("mappings");
        var dict = new Dictionary<string, string>();
        foreach (var p in mappings.EnumerateObject())
            dict[p.Name] = p.Value.GetString() ?? "";
        return new List<GoldMappingFile> { new GoldMappingFile(categoryId, channelId, dict) };
    }
}

public record GoldMappingFile(string CategoryId, string ChannelId, IReadOnlyDictionary<string, string> Mappings);
