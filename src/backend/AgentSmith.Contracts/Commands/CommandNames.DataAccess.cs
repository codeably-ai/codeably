namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-20-7534f: the step of the daily data-access-purge run.</summary>
public static partial class CommandNames
{
    /// <summary>Deletes the access log entries older than data_layer.access_log_retention_days.</summary>
    public const string PurgeDataAccess = "PurgeDataAccessCommand";
}
