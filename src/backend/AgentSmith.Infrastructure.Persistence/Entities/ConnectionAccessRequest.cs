namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-21-09b1b: a person's request for rights on a delegated connection's mailbox, which codeably cannot grant — the
/// connection, the mailbox, who asked (principal and name), the PoC they asked from, the admin's PowerShell steps, the state
/// (open | done | declined), the admin's note and who answered, and when. One open request per connection and requester.
/// </summary>
public sealed class ConnectionAccessRequest : EntityBase
{
    public long Id { get; set; }

    public string Connection { get; set; } = string.Empty;

    public string Mailbox { get; set; } = string.Empty;

    public string Principal { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public long PocId { get; set; }

    public string Steps { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public string? Note { get; set; }

    public string? AnsweredBy { get; set; }

    public long AtTicks { get; set; }

    public long? AnsweredAtTicks { get; set; }
}
