namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534a: a one-time code the sign-in page hands a PoC's guard, kept as its keyed hash only; worth nothing after
/// <see cref="ExpiresAt"/> and taken by the first exchange. It carries who signed in and the guard's state, so the exchange
/// answers only the guard that asked and only for the request it started.
/// </summary>
public sealed class PocSignInCode : EntityBase
{
    /// <summary>Lower-case hex of the code's HMAC under a key derived from the master key.</summary>
    public string CodeHash { get; set; } = string.Empty;

    public long PocId { get; set; }

    /// <summary>The token's sub.</summary>
    public string Principal { get; set; } = string.Empty;

    /// <summary>The installation's name claim's value.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The value of the claim pocs.audience.email_claim names; null when the token carries none.</summary>
    public string? Email { get; set; }

    /// <summary>The guard's state the sign-in started with.</summary>
    public string State { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}
