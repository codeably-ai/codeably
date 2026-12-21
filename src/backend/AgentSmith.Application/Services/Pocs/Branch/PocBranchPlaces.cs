using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a PoC's branch place read off the configuration the run started with — its target's source
/// repo (<see cref="PocTargetRepos"/>) and that host's pipeline file; a target no longer configured is a sentence.
/// 2026-12-20-7534j: a repository given (a project's, for a ticket branch preview) is read instead of the target's.</summary>
public sealed class PocBranchPlaces(PocsConfigSource config, PocTargetRepos repos)
{
    public (PocBranchPlace? Place, string? Problem) Resolve(string target, string branch, string folder, RepoConnection? given = null)
    {
        var all = config.All();
        if (all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, target, StringComparison.OrdinalIgnoreCase)) is not { } found)
            return (null, $"the PoC names the target '{target}', which pocs.targets no longer holds");
        var (repo, unresolved) = given is null ? repos.Source(all, found) : (given, null);
        return repo is null
            ? (null, unresolved)
            : (new PocBranchPlace(found.Name, repo, branch, folder.TrimEnd('/'), given is null ? PocPipelineTemplate.PathOf(repo.Type, found.Root) : null), null);
    }
}
