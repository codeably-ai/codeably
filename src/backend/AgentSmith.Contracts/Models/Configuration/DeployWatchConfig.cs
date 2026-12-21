namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-20-7534i: the project's <c>deploy_watch:</c> block. After a deploy settles green and the rollout lag and the window
/// have passed, a deploy-watch run compares the errors of the window before T0 (settle + lag) with the window after.
/// </summary>
public sealed class DeployWatchConfig
{
    public const string WindowKey = "deploy_watch.window_minutes";
    public const string RolloutLagKey = "deploy_watch.rollout_lag_minutes";

    /// <summary>The window before and after T0 in minutes; 0 turns the watch off. Off by default: every watch is a paid run
    /// after a green deploy, so a project says yes to it.</summary>
    public int WindowMinutes { get; set; }

    /// <summary>Minutes from settle to T0. Under GitOps settle is the merge, and the rollout follows later.</summary>
    public int RolloutLagMinutes { get; set; }

    /// <summary>What is wrong with the block, each naming the key; empty when nothing is.</summary>
    public IEnumerable<string> Problems()
    {
        if (WindowMinutes < 0) yield return $"{WindowKey} is {WindowMinutes}; it must be 0 (off) or more minutes.";
        if (RolloutLagMinutes < 0) yield return $"{RolloutLagKey} is {RolloutLagMinutes}; it must be 0 or more minutes.";
    }
}
