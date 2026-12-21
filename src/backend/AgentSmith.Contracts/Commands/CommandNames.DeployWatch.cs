namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-20-7534i: the deploy-watch run's own steps.</summary>
public static partial class CommandNames
{
    /// <summary>Maps each spec the deploy shipped to the files it changed and seeds the master's question.</summary>
    public const string DeployWatchChanges = "DeployWatchChangesCommand";

    /// <summary>Reads the deploy-watch master's finding, keeps it on the deploy record and makes it the run's result.</summary>
    public const string CollectDeployWatchFinding = "CollectDeployWatchFindingCommand";
}
