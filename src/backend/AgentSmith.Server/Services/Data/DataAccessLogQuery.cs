namespace AgentSmith.Server.Services.Data;

/// <summary>2026-12-20-7534f: the access log route's query string — every filter optional; <see cref="Cursor"/> is the id the
/// previous page ended before.</summary>
internal sealed record DataAccessLogQuery(
    string? Connection, string? Person, long? Poc, string? Project, string? Run, string? Outcome, string? From, string? To, long? Cursor);
