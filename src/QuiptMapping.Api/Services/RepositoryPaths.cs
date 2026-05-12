namespace QuiptMapping.Api.Services;

// Walk upward from hosting content root until solution + catalog_profiles.json are found.

/// <summary>
/// Resolves repository root (solution folder with <c>config/catalog_profiles.json</c>) from API content root.
/// </summary>
public static class RepositoryPaths
{
    public static string ResolveProjectRoot(string contentRootPath)
    {
        // Bounded upward search for QuiptMapping.sln + config bundle.
        var dir = Path.GetFullPath(contentRootPath);
        for (var i = 0; i < 8; i++)
        {
            if (File.Exists(Path.Combine(dir, "QuiptMapping.sln"))
                && File.Exists(Path.Combine(dir, "config", "catalog_profiles.json")))
                return dir;
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }

        // Fallback heuristics: ml.json near cwd or two levels up from Api publish output.
        dir = Path.GetFullPath(contentRootPath);
        if (File.Exists(Path.Combine(dir, "config", "ml.json"))) return dir;
        var up = Path.GetFullPath(Path.Combine(dir, "..", ".."));
        if (Directory.Exists(Path.Combine(up, "config")) && File.Exists(Path.Combine(up, "config", "ml.json"))) return up;
        var cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "config", "ml.json"))) return cwd;
        return up;
    }
}
