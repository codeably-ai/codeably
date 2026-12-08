using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services;

/// <summary>
/// 2026-12-07-ccdf: the pathspec of a force-stage. A force-stage ignores <c>.git/info/exclude</c>, so the reference
/// directory is kept out by an exclude pathspec — but only where a staged path contains it. Paired with a file
/// outside it the exclude matched nothing, and git 2.54 then answers 0 and stages nothing. Paths inside the
/// directory are dropped, as the exclude dropped them before.
/// </summary>
public static class ForceStagePathspec
{
    /// <summary>The add's paths, with the exclude when one of them is the root or an ancestor of the directory;
    /// empty when nothing is left to stage.</summary>
    public static IReadOnlyList<string> For(IReadOnlyList<string> paths)
    {
        var kept = paths.Where(p => !IsInside(Normalize(p))).ToList();
        if (kept.Count == 0) return [];
        return kept.Any(p => Contains(Normalize(p))) ? [.. kept, ReferenceDirectory.ExcludePathspec] : kept;
    }

    private static bool IsInside(string path) =>
        path == ReferenceDirectory.Path || path.StartsWith(ReferenceDirectory.Path + "/", StringComparison.Ordinal);

    private static bool Contains(string path) =>
        path is "" or "." || ReferenceDirectory.Path.StartsWith(path + "/", StringComparison.Ordinal);

    private static string Normalize(string path)
    {
        var p = path.Replace('\\', '/').TrimEnd('/');
        return p.StartsWith("./", StringComparison.Ordinal) ? p[2..] : p;
    }
}
