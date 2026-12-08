namespace AgentSmith.Infrastructure.Persistence.Models;

/// <summary>2026-12-07-77d3f: what claiming a PoC conversation answered — taken, held by another principal, or no such
/// conversation.</summary>
public sealed record PocChatClaim(bool Won, string? Holder, bool Exists)
{
    public static PocChatClaim Taken { get; } = new(true, null, true);

    public static PocChatClaim Missing { get; } = new(false, null, false);

    public static PocChatClaim HeldBy(string holder) => new(false, holder, true);
}
