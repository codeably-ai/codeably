namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534d: a person's explicit consent that one PoC's code reads a delegated connection with their access — per
/// (principal, connection, PoC), never implied by a grant. Withdrawn by deleting the row; deleted with the grant and the PoC.
/// </summary>
public sealed class DelegatedConsent : EntityBase
{
    public long Id { get; set; }

    public string Principal { get; set; } = string.Empty;

    public string Connection { get; set; } = string.Empty;

    public long PocId { get; set; }

    public long AtTicks { get; set; }
}
