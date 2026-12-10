namespace AgentSmith.Contracts.Providers;

/// <summary>2026-11-23-c81ec: an Argo CD Application's status as its API answers it — sync status ('Synced',
/// 'OutOfSync', …), health status ('Healthy', 'Progressing', 'Degraded', …) with its message, and how its last operation
/// stands ('Succeeded', 'Running', 'Failed', 'Error') with its message, each null when absent.</summary>
public sealed record ArgoApplicationState(
    string? SyncStatus, string? HealthStatus, string? HealthMessage, string? OperationPhase, string? OperationMessage)
{
    public const string Synced = "Synced";
    public const string Healthy = "Healthy";
    public const string Degraded = "Degraded";

    /// <summary>2026-12-10-0bcea: the Application that manages this one (its tracking label or annotation), null when none.</summary>
    public string? Parent { get; init; }

    /// <summary>2026-12-10-0bcea: spec.source.repoURL and spec.source.path, null when absent.</summary>
    public string? SourceRepoUrl { get; init; }

    public string? SourcePath { get; init; }

    /// <summary>2026-12-10-0bcea: the messages of status.conditions (ComparisonError, …), joined; null when none.</summary>
    public string? ConditionMessage { get; init; }

    /// <summary>Whether the last operation ended failed or in error.</summary>
    public bool OperationFailed => OperationPhase is "Failed" or "Error";
}
