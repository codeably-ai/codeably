namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-12-10-0bcea: how to recognise the app-of-apps that deploys a target's GitOps repo when the child Application does
/// not exist yet: an Application whose spec.source.repoURL is one of <see cref="RepoUrls"/> (compared without a trailing
/// '.git' or '/', case ignored) and whose spec.source.path is <see cref="Path"/> ('', '.' and '/' all mean the root).
/// </summary>
public sealed record ArgoParentHint(IReadOnlyList<string> RepoUrls, string Path)
{
    public bool Matches(string? repoUrl, string? path) =>
        repoUrl is not null && Folder(path) == Folder(Path)
        && RepoUrls.Any(url => string.Equals(Repo(url), Repo(repoUrl), StringComparison.OrdinalIgnoreCase));

    private static string Repo(string url)
    {
        var trimmed = url.Trim().TrimEnd('/');
        return trimmed.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? trimmed[..^4] : trimmed;
    }

    private static string Folder(string? path) => (path ?? string.Empty).Trim().TrimStart('.').Trim('/');
}
