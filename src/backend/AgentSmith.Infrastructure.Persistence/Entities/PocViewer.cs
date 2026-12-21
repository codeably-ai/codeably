namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534e: a person a named-mode PoC lets in besides its makers. Picked from the people the installation has seen
/// sign in (<see cref="Principal"/> set) or typed as an email (<see cref="Email"/> set, Principal null until the first
/// admitted sign-in whose email matches pins it); once pinned, only that sub matches. Times are UTC ticks.
/// </summary>
public sealed class PocViewer : EntityBase
{
    public long Id { get; set; }

    public long PocId { get; set; }

    /// <summary>The person's 'sub'; null for a typed email nobody has signed in with yet.</summary>
    public string? Principal { get; set; }

    /// <summary>The email typed for them, matched case-insensitively on the claim pocs.audience.email_claim names.</summary>
    public string? Email { get; set; }

    /// <summary>What the panel calls them: the observed name, or the typed email.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Who added them, by name.</summary>
    public string AddedBy { get; set; } = string.Empty;

    public long AddedAtTicks { get; set; }
}
