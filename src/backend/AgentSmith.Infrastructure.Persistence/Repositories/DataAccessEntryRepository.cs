using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Configurations;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-20-7534f: writes and prunes the access log. A failed write throws to the caller, which refuses the read.</summary>
public sealed class DataAccessEntryRepository(IUnitOfWork unitOfWork)
{
    public async Task AddAsync(DataAccessRecord record, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(record);
        unitOfWork.Set<DataAccessEntry>().Add(EntryOf(record));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken ct)
    {
        var ticks = olderThan.UtcTicks;
        return unitOfWork.Set<DataAccessEntry>().Where(e => e.AtTicks < ticks).ExecuteDeleteAsync(ct);
    }

    internal static DataAccessEntry EntryOf(DataAccessRecord record) => new()
    {
        AtTicks = record.At.UtcTicks, Connection = record.Connection, Environment = record.Environment,
        CallerKind = DataAccessWords.KindOf(record.Caller), Principal = record.Caller.Principal,
        PersonName = record.Caller.PersonName, RunId = record.Caller.RunId, PocId = record.Caller.PocId,
        Project = record.Caller.Project, AgentId = record.Caller.AgentId, Action = record.Action,
        QueryJson = record.QueryJson, RowCount = record.RowCount, Outcome = record.Outcome,
        Refusal = Cut(record.Refusal), RefusalCode = record.RefusalCode, DurationMs = record.DurationMs,
    };

    private static string? Cut(string? refusal) =>
        refusal is { Length: > DataAccessEntryConfiguration.RefusalLength } ? refusal[..DataAccessEntryConfiguration.RefusalLength] : refusal;
}
