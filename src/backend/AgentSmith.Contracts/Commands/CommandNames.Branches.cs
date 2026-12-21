namespace AgentSmith.Contracts.Commands;

public static partial class CommandNames
{
    /// <summary>2026-11-17-713ec: deletes the agent-smith/ branches whose pull request merged or
    /// closed and that have not moved since, in every repository of the run's project. The one step
    /// of the branch-cleanup preset.</summary>
    public const string CleanupWorkBranches = "CleanupWorkBranchesCommand";

    /// <summary>2026-12-21-5fc2: removes the ticket branch previews of the run's project whose ticket was closed or whose
    /// branch is gone — file, secrets, row. The branch-cleanup preset's step after <see cref="CleanupWorkBranches"/>.</summary>
    public const string RemoveBranchPreviews = "RemoveBranchPreviewsCommand";
}
