using AgentSmith.Application.Services.Pocs.Pipeline;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a PoC's branch place read off the configuration the run started with — its target's source
/// repo (<see cref="PocTargetRepos"/>) and that host's pipeline file; a target no longer configured is a sentence.</summary>
public sealed class PocBranchPlaces(PocsConfigSource config, PocTargetRepos repos)
{
    public (PocBranchPlace? Place, string? Problem) Resolve(string target, string branch, string folder)
    {
        var all = config.All();
        if (all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, target, StringComparison.OrdinalIgnoreCase)) is not { } found)
            return (null, $"the PoC names the target '{target}', which pocs.targets no longer holds");
        var (repo, unresolved) = repos.Source(all, found);
        return repo is null
            ? (null, unresolved)
            : (new PocBranchPlace(found.Name, repo, branch, folder.TrimEnd('/'), PocPipelineTemplate.PathOf(repo.Type, found.Root)), null);
    }
}
