namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534f: one entry of the access log — who read which connection (the caller: a run's agent or a PoC app's
/// person), what was asked as it was sent (<see cref="QueryJson"/>: the DataQuery or the tool call; null for a describe),
/// how many rows came back and whether it was answered or refused, and why. Review fix 2026-12-21 (09b1b): and the
/// connector's structured refusal code, when it set one.
/// </summary>
public sealed record DataAccessRecord(
    DateTimeOffset At,
    string Connection,
    string? Environment,
    DataCaller Caller,
    string Action,
    string? QueryJson,
    int? RowCount,
    string Outcome,
    string? Refusal,
    long DurationMs,
    string? RefusalCode = null);
