using AgentSmith.Contracts.Data;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534f: a composition without a database has nowhere to record a read, so every read is refused — the
/// log is complete or the read does not happen. Nothing is kept, so nothing is purged.</summary>
public sealed class NoDataAccessLog : IDataAccessLog
{
    public const string Why = "this installation has no database to keep the access log in";

    public Task RecordAsync(DataAccessRecord record, CancellationToken ct) => throw new InvalidOperationException(Why);

    public Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken ct) => Task.FromResult(0);
}
