using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-10-0bcea: a PoC branch's head commit asked of the source repo's host in one call (<see cref="IBranchHeadReader"/>),
/// no sandbox. Unknown (Known false) when the target is gone, the host answers no heads, or asking failed — the caller
/// then reads the branch the old way.
/// </summary>
public sealed class PocBranchHead(PocBranchPlaces places, ISourceProviderFactory sources, ILogger<PocBranchHead> logger)
{
    public async Task<(bool Known, string? Sha)> ReadAsync(
        string target, string branch, string folder, CancellationToken ct, AgentSmith.Contracts.Models.Configuration.RepoConnection? repo = null)
    {
        var (place, _) = places.Resolve(target, branch, folder, repo); // 2026-12-20-7534j: a project's repository, given
        if (place is null) return (false, null);
        try
        {
            return sources.Create(place.Repo) is IBranchHeadReader heads
                ? (true, await heads.GetBranchHeadAsync(new BranchName(place.Branch), ct))
                : (false, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogInformation(ex, "The head of {Branch} in {Repo} could not be asked; the branch is read instead", place.Branch, place.Repo.Name);
            return (false, null);
        }
    }
}
