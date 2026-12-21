namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>2026-12-21-09b1b: a mailbox access request as the admin inbox and its requester see it.</summary>
internal sealed record ConnectionAccessRequestView(
    long Id, string Connection, string Mailbox, string Requester, long PocId, string Steps, string State, string? Note,
    string? AnsweredBy, DateTimeOffset At, DateTimeOffset? AnsweredAt);
