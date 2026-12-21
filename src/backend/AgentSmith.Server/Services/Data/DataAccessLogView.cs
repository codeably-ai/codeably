using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Data;

/// <summary>2026-12-20-7534f: one access log row as the dashboard shows it.</summary>
internal sealed record DataAccessLogView(
    long Id, DateTimeOffset At, string Connection, string? Environment, string CallerKind, string? Principal, string? PersonName,
    string? RunId, long? PocId, string? Project, string? AgentId, string Action, string? Query, int? RowCount, string Outcome,
    string? Refusal, long DurationMs)
{
    public static DataAccessLogView Of(DataAccessEntry e) => new(
        e.Id, new DateTimeOffset(e.AtTicks, TimeSpan.Zero), e.Connection, e.Environment, e.CallerKind, e.Principal, e.PersonName,
        e.RunId, e.PocId, e.Project, e.AgentId, e.Action, e.QueryJson, e.RowCount, e.Outcome, e.Refusal, e.DurationMs);
}
