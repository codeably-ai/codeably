namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>2026-12-20-7534i: after a deploy settled green, its master compares the error signatures before and after over
    /// the project's window and ties a new one to a spec the deploy shipped. Started by the deploy follow, never routed.</summary>
    public const string DeployWatchName = "deploy-watch";

    /// <summary>2026-12-20-7534i: the master a deploy-watch run loads (agent-smith-skills), output_schema finding.</summary>
    public const string DeployWatchMaster = "deploy-watch-master";

    public static readonly IReadOnlyList<string> DeployWatch =
    [
        CommandNames.LoadCatalog,
        CommandNames.CheckoutSource,
        CommandNames.DeployWatchChanges,
        CommandNames.AgenticMaster,
        CommandNames.CollectDeployWatchFinding,
    ];
}
