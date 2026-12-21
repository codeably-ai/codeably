using AgentSmith.Contracts.Data;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534f: one access as it was asked — the connection, the caller, the action, what was sent (null for a
/// describe) and when it started (TimeProvider timestamp), for the access log entry written once it is answered.</summary>
public sealed record DataAccessAttempt(string Connection, DataCaller Caller, string Action, object? Sent, long StartedAt);
