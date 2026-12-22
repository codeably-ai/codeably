namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>2026-12-21-09b1b: an admin's answer to a mailbox access request — an optional note the requester reads.</summary>
internal sealed record ConnectionAccessAnswer(string? Note);
