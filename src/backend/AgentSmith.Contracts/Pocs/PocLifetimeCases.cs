namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-23-c81ee: why the lifetime pass started a run — the seed ContextKeys.PocLifetimeCase carries it into the run.
/// 2026-12-02-765fc: one case is left. An expired PoC with a deployment gets its deployment deleted (<see cref="Expiry"/>),
/// whether its owner saw a reminder or not; the PoC itself stays. Nothing deletes a whole PoC automatically.
/// </summary>
public static class PocLifetimeCases
{
    public const string Expiry = "expiry";

    /// <summary>2026-12-07-77d3f: an expired draft — a chat-built PoC never published — is removed with its branch, preview,
    /// schemas and conversation's build sandbox.</summary>
    public const string DraftExpiry = "draft-expiry";

    public static IReadOnlyList<string> All { get; } = [Expiry, DraftExpiry];

    public static bool IsCase(string? text) => text is not null && All.Contains(text, StringComparer.Ordinal);

    /// <summary>The act (PocActKinds) a case is carried out by: Delete deployment; 77d3f: a draft's removal.</summary>
    public static string ActOf(string lifetimeCase) => lifetimeCase == DraftExpiry ? PocActKinds.RemoveDraft : PocActKinds.Delete;
}
