using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.A2a;

/// <summary>
/// 2026-12-15-4d80c: the webhooks A2A clients registered on their tasks — the rows and their vault values, written and
/// removed together. Each belongs to one conversation and to the principal who registered it (<see cref="A2aPushOwner"/>):
/// only they count, find, list, delete or are posted to through it. Server/A2a reaches them only through this port.
/// </summary>
internal interface IA2aPushTargets
{
    /// <summary>Why no webhook credential can be sealed or opened now (no or a malformed master key); null with a key.</summary>
    string? Unavailable { get; }

    /// <summary>How many webhooks the owner holds on the conversation.</summary>
    Task<int> CountAsync(A2aPushOwner owner, CancellationToken ct);

    Task<A2aPushTarget?> FindAsync(A2aPushOwner owner, string configId, CancellationToken ct);

    /// <summary>The owner's webhooks on the conversation, oldest first.</summary>
    Task<IReadOnlyList<A2aPushTarget>> ListAsync(A2aPushOwner owner, CancellationToken ct);

    /// <summary>The row and its credentials and token in one transaction, sealed as <paramref name="setBy"/>; an id the
    /// registrant holds on the task already throws <see cref="A2aPushConflictException"/>.</summary>
    Task<A2aPushTarget> AddAsync(A2aPushTargetInput input, string setBy, CancellationToken ct);

    /// <summary>The row and its vault values in one transaction; false when the owner holds no webhook by that id.</summary>
    Task<bool> DeleteAsync(A2aPushOwner owner, string configId, CancellationToken ct);

    /// <summary>The owner's webhooks on the conversation with their values opened, read now, for a delivery.</summary>
    Task<IReadOnlyList<A2aPushDelivery>> DeliveriesAsync(A2aPushOwner owner, CancellationToken ct);
}

/// <summary>2026-12-15-4d80c: whose webhooks — one principal's on one conversation (the session behind the task id now,
/// so a conversation reopened on a dialog id never inherits an earlier one's).</summary>
internal sealed record A2aPushOwner(string DialogId, string SessionId, string Registrant);

/// <summary>2026-12-15-4d80c: one registered webhook as it is answered — never its credentials or token.</summary>
internal sealed record A2aPushTarget(string ConfigId, string DialogId, string Url, string? Scheme);

/// <summary>2026-12-15-4d80c: a webhook to register on a conversation for its registrant, its secret values held redacted.</summary>
internal sealed record A2aPushTargetInput(
    string DialogId, string SessionId, string Registrant, string ConfigId, string Url, string? Scheme, SecretInput? Credentials,
    SecretInput? Token);

/// <summary>
/// 2026-12-15-4d80c: one webhook ready for a POST — its Authorization value ({scheme} {credentials}) and token, or
/// <see cref="Unreadable"/>: why a value of it did not open, so it is skipped rather than posted to without them.
/// </summary>
internal sealed record A2aPushDelivery(string ConfigId, string Url, SecretInput? Authorization, SecretInput? Token, string? Unreadable);

/// <summary>2026-12-15-4d80c: the registrant holds a webhook by that id on the task already (a concurrent create won).</summary>
internal sealed class A2aPushConflictException(string configId, Exception inner)
    : Exception($"A push notification config {configId} is registered on the task already.", inner);
