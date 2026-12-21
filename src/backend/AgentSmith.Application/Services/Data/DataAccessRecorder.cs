using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534f: writes the access log entry of one answered or refused access before its answer leaves, and fails
/// closed — an access whose entry cannot be written is refused, naming why. Used by the data layer and by a run's
/// connection calls.
/// </summary>
public sealed class DataAccessRecorder(IDataAccessLog log, IConfigStore store, TimeProvider clock, ILogger<DataAccessRecorder> logger)
{
    public const string NotRecorded = "The access was refused because its access log entry could not be written";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public DataAccessAttempt Begin(string connection, DataCaller caller, string action, object? sent) =>
        new(connection ?? string.Empty, caller, action, sent, clock.GetTimestamp());

    /// <summary>The answer when its entry is written; otherwise a Failed refusal naming why.</summary>
    public async Task<DataAnswer<T>> SealAsync<T>(DataAccessAttempt attempt, DataAnswer<T> answer, int? rowCount, CancellationToken ct)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(answer);
        var refusal = await RecordAsync(attempt, answer.Refusal, answer.Refusal is null ? rowCount : null, ct, answer.Code);
        return refusal is null ? answer : DataAnswer<T>.Refused(DataRefusalKind.Failed, refusal);
    }

    /// <summary>Writes the entry, with the refusal's structured code when there is one; null when written, else the refusal
    /// the access ends with.</summary>
    public async Task<string?> RecordAsync(DataAccessAttempt attempt, string? refusal, int? rowCount, CancellationToken ct, string? refusalCode = null)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        try
        {
            await log.RecordAsync(RecordOf(attempt, refusal, rowCount) with { RefusalCode = refusal is null ? null : refusalCode }, ct);
            return null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Access log entry for connection {Connection} not written; the access is refused", attempt.Connection);
            return ex is InvalidOperationException { Message: NoDataAccessLog.Why } ? $"{NotRecorded}: {NoDataAccessLog.Why}." : $"{NotRecorded}.";
        }
    }

    private DataAccessRecord RecordOf(DataAccessAttempt attempt, string? refusal, int? rowCount) => new(
        clock.GetUtcNow(), attempt.Connection, EnvironmentOf(attempt.Connection), attempt.Caller, attempt.Action,
        attempt.Sent is null ? null : JsonSerializer.Serialize(attempt.Sent, Json), rowCount,
        refusal is null ? DataAccessWords.Answered : DataAccessWords.Refused, refusal,
        (long)clock.GetElapsedTime(attempt.StartedAt).TotalMilliseconds);

    private string? EnvironmentOf(string connection) =>
        store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, connection.Trim()))?.Environment;
}
