using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: writes a PoC conversation's folder to the PoC's branch through the existing PocFolderWrite — its own
/// fresh git sandbox of the project's generic image, so the model's build sandbox never holds a token — and answers the
/// commit, or throws <see cref="InvalidOperationException"/> naming why nothing was written.
/// </summary>
public sealed class PocBuildBranchWrite(PocFolderWrite folders, PocsConfigSource config, PocTargetRepos repos)
{
    public async Task<string> WriteAsync(
        PocBuildTurn turn, PocPreviewSubject poc, IReadOnlyList<ReferenceSetFile> files, string what, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(turn);
        ArgumentNullException.ThrowIfNull(poc);
        var all = config.All();
        var target = all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds");
        var (repo, unresolved) = repos.Source(all, target);
        if (repo is null) throw new InvalidOperationException(unresolved ?? "the target's source repository is not resolved");
        var project = turn.Project ?? throw new InvalidOperationException("the turn names no project");
        var spot = new PocSourceSpot(poc.Folder, poc.Branch, PocPipelineTemplate.PathOf(repo.Type, target.Root));
        return await folders.WriteAsync(project, repo, spot, files, $"poc {poc.Name}: {what}\n\nCo-authored-by: {turn.Actor}", ct);
    }
}
