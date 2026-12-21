namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>2026-12-21-09b1b: a person's request for a delegated connection's mailbox, asked from the PoC that was refused.</summary>
internal sealed record ConnectionAccessAsk(long? Poc);
