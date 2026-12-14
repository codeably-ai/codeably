namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-14-666cf: GET /api/delivery's query — the period and offset (2026-10-25-0099b, 2026-11-12-aeddb), the
/// project chips, and the filters: q, kind, outcome, startedBy, and from/to (UTC dates, winning over the period).
/// </summary>
public sealed record DeliveryQueryParameters(
    string? Period = null,
    int? Offset = null,
    string[]? Project = null,
    string? Q = null,
    string[]? Kind = null,
    string[]? Outcome = null,
    string[]? StartedBy = null,
    string? From = null,
    string? To = null);
