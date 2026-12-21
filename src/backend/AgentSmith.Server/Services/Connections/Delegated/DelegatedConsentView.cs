namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-20-7534d: a PoC a person allowed to read a delegated connection with their access, and when.</summary>
internal sealed record DelegatedConsentView(long PocId, string Title, DateTimeOffset At);
