namespace AgentSmith.Contracts.Deployment;

/// <summary>2026-12-20-7534i: keeps a deploy watch's finding on the deploy record it followed (DeployRecords.WatchFindingJson),
/// where the follow's proposal pass reads it.</summary>
public interface IDeployWatchFindings
{
    Task SaveAsync(string deployRunId, DeployWatchFinding finding, CancellationToken ct);
}
