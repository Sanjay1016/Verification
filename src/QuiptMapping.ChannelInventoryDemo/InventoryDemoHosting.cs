using QuiptMapping.Ml;

namespace QuiptMapping.ChannelInventoryDemo;

/// <summary>
/// Finds config files and loads ml.json like the main API so optional ML models work in this demo.
/// </summary>
public static class InventoryDemoHosting
{
    public static string ResolveContentRoot(IWebHostEnvironment env)
    {
        // If we started from the build output folder, step up until we see config/ml.json.
        var dir = env.ContentRootPath;
        if (File.Exists(Path.Combine(dir, "config", "ml.json"))) return dir;
        var up = Path.GetFullPath(Path.Combine(dir, "..", ".."));
        if (File.Exists(Path.Combine(up, "config", "ml.json"))) return up;
        return Directory.GetCurrentDirectory();
    }

    public static MlConfig LoadMlConfig(IWebHostEnvironment env) =>
        MlConfigLoader.LoadFromContentRoot(ResolveContentRoot(env));
}
