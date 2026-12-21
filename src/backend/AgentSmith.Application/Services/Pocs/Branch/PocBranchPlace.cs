using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: where a PoC's branch revision lives — its target, that target's source repo, the PoC's branch and folder,
/// and the build pipeline file PocFolderWrite carries onto every commit of that branch (null for a host that runs none).
/// 2026-12-20-7534j: an empty folder is the repository's root (a ticket branch preview's default).</summary>
public sealed record PocBranchPlace(string Target, RepoConnection Repo, string Branch, string Folder, string? PipelinePath)
{
    /// <summary>The folder as a git pathspec: '&lt;folder&gt;/', or '.' for the root.</summary>
    public string PathSpec => Folder.Length == 0 ? "." : Folder.TrimEnd('/') + "/";

    /// <summary>The folder as a sparse-checkout pattern: '/&lt;folder&gt;/', or '/*' for the root.</summary>
    public string SparsePattern => Folder.Length == 0 ? "/*" : $"/{Folder.TrimEnd('/')}/";
}
