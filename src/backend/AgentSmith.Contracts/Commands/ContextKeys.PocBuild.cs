namespace AgentSmith.Contracts.Commands;

public static partial class ContextKeys
{
    /// <summary>2026-12-07-77d3f: a PoC conversation's turn (PocBuildTurn) — the conversation, the poster's shaping port, the
    /// PoC it builds and its build sandbox once opened. Seeded in memory by the turn runner, never checkpointed.</summary>
    public const string PocBuildTurn = "PocBuildTurn";
}
