namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-20-7534i: what the deploy follow seeds a deploy-watch run with — strings only, so they survive the queue.
/// </summary>
public static partial class ContextKeys
{
    /// <summary>The run id of the deploy record the watch follows.</summary>
    public const string DeployWatchRecord = "DeployWatchRecord";

    /// <summary>The environment the deploy went to; only its connections are mounted.</summary>
    public const string DeployWatchEnvironment = "DeployWatchEnvironment";

    /// <summary>The version the deploy shipped, and the one the last green deploy of the same environment shipped (absent on
    /// the first).</summary>
    public const string DeployWatchVersion = "DeployWatchVersion";

    /// <inheritdoc cref="DeployWatchVersion"/>
    public const string DeployWatchPreviousVersion = "DeployWatchPreviousVersion";

    /// <summary>T0 (settle + rollout lag) as ISO 8601, and the window in minutes: before is [T0-w, T0), after [T0, T0+w).</summary>
    public const string DeployWatchAt = "DeployWatchAt";

    /// <inheritdoc cref="DeployWatchAt"/>
    public const string DeployWatchWindowMinutes = "DeployWatchWindowMinutes";

    /// <summary>The closing a finding master's prompt ends with when the run's own step set one; absent: the investigation's.
    /// </summary>
    public const string FindingClosing = "FindingClosing";

    /// <summary>The finding CollectDeployWatchFinding read (DeployWatchFinding).</summary>
    public const string DeployWatchFinding = "DeployWatchFinding";
}
