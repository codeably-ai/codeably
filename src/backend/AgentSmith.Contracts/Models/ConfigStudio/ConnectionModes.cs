namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-20-7534b: whose rights a connection reads with — <see cref="Technical"/>: the connection's own credential;
/// <see cref="Delegated"/>: the person's own grant, which waits for delegated runs (2026-12-20-7534d).
/// </summary>
public static class ConnectionModes
{
    public const string Technical = "technical";
    public const string Delegated = "delegated";

    public static IReadOnlyList<string> All { get; } = [Technical, Delegated];
}
