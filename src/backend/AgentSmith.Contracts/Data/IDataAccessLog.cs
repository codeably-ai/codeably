namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534f: the access log of every data-layer read and every connection call in a run. A write that fails throws,
/// and the read it records is refused: the log is complete or the read does not happen.
/// </summary>
public interface IDataAccessLog
{
    Task RecordAsync(DataAccessRecord record, CancellationToken ct);

    /// <summary>Deletes every entry recorded before <paramref name="olderThan"/>; how many.</summary>
    Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken ct);
}
