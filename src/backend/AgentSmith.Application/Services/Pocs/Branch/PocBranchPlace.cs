using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: where a PoC's branch revision lives — its target, that target's source repo, the PoC's branch and folder,
/// and the build pipeline file PocFolderWrite carries onto every commit of that branch (null for a host that runs none).</summary>
public sealed record PocBranchPlace(string Target, RepoConnection Repo, string Branch, string Folder, string? PipelinePath);
