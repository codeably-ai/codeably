namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534e: a refused person's request to view a named-mode PoC — who asked (sub, name, email as their sign-in
/// carried them), when (UTC ticks), and its state (PocAccessRequestStates). One open request per person and PoC; a maker
/// accepts it (the person becomes a viewer) or declines it.
/// </summary>
public sealed class PocAccessRequest : EntityBase
{
    public long Id { get; set; }

    public long PocId { get; set; }

    public string Principal { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Email { get; set; }

    public long AtTicks { get; set; }

    public string State { get; set; } = AgentSmith.Contracts.Pocs.PocAccessRequestStates.Open;
}
