namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-21-09b1a: the last scope Test of a technical mail connection — one row per connection (its name lower-cased), the
/// fingerprint of what was tested, the state, Graph's status and error code for the mailbox and the probe (never a message
/// id), who ran it and when. No foreign key: a connection lives in the config catalog.
/// </summary>
public sealed class ConnectionScopeTest : EntityBase
{
    public long Id { get; set; }

    public string Connection { get; set; } = string.Empty;

    public string Fingerprint { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public int? MailboxStatus { get; set; }

    public string? MailboxCode { get; set; }

    public int? ProbeStatus { get; set; }

    public string? ProbeCode { get; set; }

    public string By { get; set; } = string.Empty;

    public long AtTicks { get; set; }
}
