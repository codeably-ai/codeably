namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-20-7534b: whose rights a connection reads with — <see cref="Technical"/>: the connection's own credential;
/// <see cref="Delegated"/>: the person's own grant (2026-12-20-7534d: a PoC app reads it for a person who consented).
/// </summary>
public static class ConnectionModes
{
    public const string Technical = "technical";
    public const string Delegated = "delegated";

    public static IReadOnlyList<string> All { get; } = [Technical, Delegated];
}
