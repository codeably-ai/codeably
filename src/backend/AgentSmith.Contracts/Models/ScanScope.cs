namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-10-0e50a: the one origin a scan of a live target may touch — the scheme, host and port
/// of the target the operator named, and the path under it. The scope is what was named; there is
/// no second list that could disagree with it.
/// </summary>
public sealed record ScanScope(string Origin, string BasePath)
{
    /// <summary>The scope of a target URL. A target that is not an absolute http(s) URL has no scope.</summary>
    public static ScanScope Of(string target)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException($"A scan target must be an absolute http(s) URL, not '{target}'.", nameof(target));

        return new ScanScope(uri.GetLeftPart(UriPartial.Authority), uri.AbsolutePath.TrimEnd('/'));
    }

    /// <summary>The target's scheme, "http" or "https".</summary>
    public string Scheme => new Uri(Origin).Scheme;

    /// <summary>The target's host and, when it is not the scheme's default, its port.</summary>
    public string Authority => new Uri(Origin).Authority;

    /// <summary>True when <paramref name="url"/> is an absolute URL on this scope's origin.</summary>
    public bool Contains(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), Origin, StringComparison.OrdinalIgnoreCase);

    /// <summary>The origin and base path joined with <paramref name="path"/>, one slash between them.</summary>
    public string Join(string path)
    {
        var tail = string.IsNullOrEmpty(path) || path == "/" ? string.Empty : "/" + path.TrimStart('/');
        var joined = Origin + BasePath + tail;
        return joined.Length > Origin.Length ? joined : Origin;
    }
}
