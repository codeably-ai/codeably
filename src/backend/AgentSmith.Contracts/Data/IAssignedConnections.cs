namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: the connection names given to a PoC (its PocConnections rows) — what an app of that PoC, and
/// an agent building it, may read. A scope per question.</summary>
public interface IAssignedConnections
{
    Task<IReadOnlyList<string>> ForPocAsync(long pocId, CancellationToken ct);
}
