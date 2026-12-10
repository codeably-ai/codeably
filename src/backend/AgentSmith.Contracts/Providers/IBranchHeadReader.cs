using AgentSmith.Domain.Models;

namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-12-10-0bcea: a source provider that answers a branch's head commit with one host call, no clone — so a PoC
/// preview's wake checks whether a chat turn moved the branch without opening a sandbox. Null when the branch is not
/// there; auth and transport errors propagate.
/// </summary>
public interface IBranchHeadReader
{
    Task<string?> GetBranchHeadAsync(BranchName branch, CancellationToken cancellationToken);
}
