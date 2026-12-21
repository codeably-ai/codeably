namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-21-09b1a: the last scope Test of a technical mail connection — the fingerprint of what it tested (tenant, client,
/// mailbox, probe, secret name), its state, Graph's status and error code for each read (never a message id), who ran it
/// and when.
/// </summary>
public sealed record ConnectionScopeTestRecord(
    string Connection,
    string Fingerprint,
    string State,
    int? MailboxStatus,
    string? MailboxCode,
    int? ProbeStatus,
    string? ProbeCode,
    string By,
    DateTimeOffset At);
