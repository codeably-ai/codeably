namespace AgentSmith.Contracts.Commands;

public static partial class ContextKeys
{
    /// <summary>2026-12-07-77d3f: a PoC conversation's turn (PocBuildTurn) — the conversation, the poster's shaping port, the
    /// PoC it builds and its build sandbox once opened. Seeded in memory by the turn runner, never checkpointed.</summary>
    public const string PocBuildTurn = "PocBuildTurn";

    /// <summary>2026-12-10-0bceb: the output of a red check at the turn's end — set once, when the master is sent back to
    /// repair it; its presence means the repair pass ran.</summary>
    public const string PocBuildCheckRed = "PocBuildCheckRed";

    /// <summary>2026-12-10-0bceb: the master's answer of the turn's first pass, kept while the repair pass runs.</summary>
    public const string PocBuildFirstAnswer = "PocBuildFirstAnswer";
}
