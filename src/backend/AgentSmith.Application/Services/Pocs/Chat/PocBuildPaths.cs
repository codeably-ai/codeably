namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: the PoC's folder in its build sandbox, and a path the model names resolved inside it. A path is taken
/// relative to /work/poc or as an absolute path under it; one that leaves it ('..', another root) resolves to nothing.
/// </summary>
public static class PocBuildPaths
{
    public const string Root = "/work/poc";

    /// <summary>2026-12-10-0bcec: the conversation's uploads, one folder per set, outside the PoC so nothing pushes them.</summary>
    public const string Uploads = "/work/uploads";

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

    /// <summary>2026-12-10-0bcec: where read_file may read — a file of the PoC, or an upload under /work/uploads (absolute,
    /// no '..'); null for anything else.</summary>
    public static string? Readable(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var trimmed = path.Trim().Replace('\\', '/');
        if (!trimmed.StartsWith(Uploads + "/", StringComparison.Ordinal))
            return Relative(path) is { } relative ? Absolute(relative) : null;
        var parts = trimmed[(Uploads.Length + 1)..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 || parts.Any(p => p is ".." or ".") ? null : $"{Uploads}/{string.Join('/', parts)}";
    }

    /// <summary>The absolute path of a relative one.</summary>
    public static string Absolute(string relative) => $"{Root}/{relative}";

    /// <summary>The sentence a path outside the folder is refused with.</summary>
    public static string Outside(string? path) =>
        $"Error: '{path}' is not inside {Root}; every path is relative to the PoC folder or absolute under it.";

    /// <summary>2026-12-10-0bcec: the sentence a read outside the PoC and the uploads is refused with.</summary>
    public static string Unreadable(string? path) =>
        $"Error: '{path}' is neither inside {Root} nor an upload under {Uploads}; read a file of the PoC or an upload.";
}
