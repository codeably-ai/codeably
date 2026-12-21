namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-20-7534d: one of a person's grants as Your connections shows it — the connection, the mailbox it reads
/// (null: their own), live or expired, when it was granted and last used, and the PoCs they allowed to read it.</summary>
internal sealed record DelegatedGrantView(
    long Id, string Connection, string? Mailbox, string State, DateTimeOffset GrantedAt, DateTimeOffset? LastUsed,
    IReadOnlyList<DelegatedConsentView> Pocs);
