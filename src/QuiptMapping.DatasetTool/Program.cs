using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuiptMapping.Adapters;
using QuiptMapping.Inference;
using QuiptMapping.Ml;

// CLI tool: aggregate gold JSON, per-profile specs, and DatasetBuilder into artifacts/ml/dataset.csv.

var projectRoot = FindProjectRoot();
var outPath = Path.Combine(projectRoot, "artifacts", "ml", "dataset.csv");
var goldDir = Path.Combine(projectRoot, "samples", "gold");
var goldByProfileDir = Path.Combine(goldDir, "by-profile");
var quiptPath = Path.Combine(projectRoot, "samples", "quipt-spec.json");
var channelPath = Path.Combine(projectRoot, "samples", "channel-spec.json");
var mlPath = Path.Combine(projectRoot, "config", "ml.json");

var services = new ServiceCollection();
services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Information));
services.AddInferenceServices();
services.AddSingleton<FeatureExtractor>();
services.AddSingleton<DatasetBuilder>();
services.AddSingleton(_ => LoadMlConfig(mlPath));

var sp = services.BuildServiceProvider();
var mlCfg = sp.GetRequiredService<MlConfig>();

var quiptJson = File.ReadAllText(quiptPath);
var channelJson = File.ReadAllText(channelPath);
var quiptAdapter = new QuiptSpecAdapter(Microsoft.Extensions.Logging.Abstractions.NullLogger<QuiptSpecAdapter>.Instance);
var channelAdapter = new ChannelSpecAdapter(Microsoft.Extensions.Logging.Abstractions.NullLogger<ChannelSpecAdapter>.Instance);
var source = quiptAdapter.ParseJson(quiptJson);
var target = channelAdapter.ParseJson(channelJson);

var fe = sp.GetRequiredService<FeatureExtractor>();
var h = sp.GetRequiredService<HeuristicMatchScorer>();
var builder = new DatasetBuilder(fe, h);

var goldFiles = new List<GoldMappingFile>();
var profileGold = Directory.Exists(goldByProfileDir)
    ? Directory.GetFiles(goldByProfileDir, "*.json", SearchOption.TopDirectoryOnly)
    : Array.Empty<string>();
if (profileGold.Length > 0)
{
    foreach (var f in profileGold)
        goldFiles.AddRange(DatasetBuilder.LoadGoldFile(f));
}
else if (Directory.Exists(goldDir))
{
    // Legacy flat gold directory when per-profile split is absent.
    foreach (var f in Directory.GetFiles(goldDir, "*.json", SearchOption.TopDirectoryOnly))
        goldFiles.AddRange(DatasetBuilder.LoadGoldFile(f));
}

var legacyGold = Path.Combine(projectRoot, "samples", "gold-mapping.json");
if (profileGold.Length == 0 && File.Exists(legacyGold))
    goldFiles.AddRange(DatasetBuilder.LoadGoldFile(legacyGold));

if (goldFiles.Count == 0)
{
    Console.WriteLine("No gold mapping files found.");
    return 1;
}

var catalogProfilesPath = Path.Combine(projectRoot, "config", "catalog_profiles.json");
if (profileGold.Length > 0 && File.Exists(catalogProfilesPath))
{
    if (File.Exists(outPath))
        File.Delete(outPath);
    // One CSV build per catalog profile slice so rows carry correct spec ids.
    using var catalogDoc = JsonDocument.Parse(File.ReadAllText(catalogProfilesPath));
    var profiles = catalogDoc.RootElement.GetProperty("profiles").EnumerateArray().ToList();
    var started = false;
    foreach (var prof in profiles)
    {
        var qRel = prof.GetProperty("quiptSpecRelativePath").GetString()!;
        var cRel = prof.GetProperty("channelSpecRelativePath").GetString()!;
        var quiptId = prof.GetProperty("quiptSpecId").GetString()!;
        var chId = prof.GetProperty("channelSpecId").GetString()!;
        var slice = goldFiles
            .Where(g => string.Equals(g.CategoryId, quiptId, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(g.ChannelId, chId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (slice.Count == 0)
            continue;
        // Reload specs for this profile row — quipt/channel JSON can differ per demo template.
        var qPath = Path.Combine(projectRoot, qRel.Replace('/', Path.DirectorySeparatorChar));
        var cPath = Path.Combine(projectRoot, cRel.Replace('/', Path.DirectorySeparatorChar));
        var src = quiptAdapter.ParseJson(File.ReadAllText(qPath));
        var tgt = channelAdapter.ParseJson(File.ReadAllText(cPath));
        builder.Build(slice, src, tgt, outPath, mlCfg, appendIfExists: started);
        started = true;
    }

    if (!started)
    {
        Console.WriteLine("No gold slices matched catalog_profiles.json; falling back to single samples/quipt-spec + channel-spec.");
        builder.Build(goldFiles, source, target, outPath, mlCfg);
    }
}
else
{
    builder.Build(goldFiles, source, target, outPath, mlCfg);
}

Console.WriteLine($"Wrote {outPath} ({File.ReadAllLines(outPath).Length - 1} data rows)");
return 0;

static string FindProjectRoot()
{
    // Walk parents until solution file found (similar to RepositoryPaths heuristics).
    var dir = Directory.GetCurrentDirectory();
    for (var i = 0; i < 6; i++)
    {
        if (File.Exists(Path.Combine(dir, "QuiptMapping.sln"))) return dir;
        dir = Directory.GetParent(dir)?.FullName ?? dir;
    }
    return Directory.GetCurrentDirectory();
}

static MlConfig LoadMlConfig(string path)
{
    // Dataset generation only needs sampling knobs from ml.json; missing file → benign defaults.
    if (!File.Exists(path))
        return new MlConfig();
    var json = File.ReadAllText(path);
    return JsonSerializer.Deserialize<MlConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new MlConfig();
}
