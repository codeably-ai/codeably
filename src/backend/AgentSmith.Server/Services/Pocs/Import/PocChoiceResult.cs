using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Import;

/// <summary>2026-12-15-1de8c: the PoC an import goes to, or why not, and what the choice wrote that an import whose
/// upload is gone must take back: nothing for a replace of a live PoC.</summary>
internal sealed record PocChoiceResult(Poc? Poc, PocRefusal? Refusal, PocImportUndo? Undo = null)
{
    public static implicit operator PocChoiceResult((Poc? Poc, PocRefusal? Refusal) result) => new(result.Poc, result.Refusal);

    public void Deconstruct(out Poc? poc, out PocRefusal? refusal) => (poc, refusal) = (Poc, Refusal);
}

/// <summary>2026-12-15-1de8c: an inserted PoC row is deleted; a revived one is refused again under its earlier title.</summary>
internal sealed record PocImportUndo(long PocId, string? RevivedFromTitle)
{
    public static PocImportUndo Inserted(long pocId) => new(pocId, null);

    public static PocImportUndo Revived(long pocId, string title) => new(pocId, title);
}
