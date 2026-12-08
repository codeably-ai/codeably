namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: the PoC's folder in its build sandbox, and a path the model names resolved inside it. A path is taken
/// relative to /work/poc or as an absolute path under it; one that leaves it ('..', another root) resolves to nothing.
/// </summary>
public static class PocBuildPaths
{
    public const string Root = "/work/poc";

    /// <summary>The path relative to the PoC folder, or null when it is empty or leaves the folder.</summary>
    public static string? Relative(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var trimmed = path.Trim().Replace('\\', '/');
        if (trimmed.StartsWith(Root + "/", StringComparison.Ordinal)) trimmed = trimmed[(Root.Length + 1)..];
        else if (trimmed.StartsWith('/')) return null;
        var parts = new List<string>();
        foreach (var part in trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..") return null;
            if (part != ".") parts.Add(part);
        }
        return parts.Count == 0 ? null : string.Join('/', parts);
    }

    /// <summary>The absolute path of a relative one.</summary>
    public static string Absolute(string relative) => $"{Root}/{relative}";

    /// <summary>The sentence a path outside the folder is refused with.</summary>
    public static string Outside(string? path) =>
        $"Error: '{path}' is not inside {Root}; every path is relative to the PoC folder or absolute under it.";
}
