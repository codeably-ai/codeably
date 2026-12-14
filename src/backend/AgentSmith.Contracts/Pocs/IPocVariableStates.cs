namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-14-666cd: a PoC's variables by name, kind and set time — the secrets' states from the vault
/// (SecretScope.Poc) and the plain ones from the Poc row — for the preview's render stamp, the builder's prompt and the
/// answer to a question asking for one. Names only: nothing here returns a value.</summary>
public interface IPocVariableStates
{
    Task<IReadOnlyList<PocVariableState>> ReadAsync(long pocId, CancellationToken ct);
}
