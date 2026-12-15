using AgentSmith.Contracts.Models;
using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80c: the webhooks in memory — what was stored with whose name, a vault that may be unavailable,
/// and a config whose values a case marks as not opening.</summary>
internal sealed class A2aFakePushTargets : IA2aPushTargets
{
    private readonly List<(A2aPushTargetInput Input, string SetBy)> _stored = [];

    public string? Unavailable { get; set; }

    /// <summary>Config id → why its values do not open.</summary>
    public Dictionary<string, string> Unreadable { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<(A2aPushTargetInput Input, string SetBy)> Stored
    {
        get { lock (_stored) return [.. _stored]; }
    }

    public Task<int> CountAsync(A2aPushOwner owner, CancellationToken ct) => Task.FromResult(Of(owner).Count);

    /// <summary>The next add loses a race for its id, as a unique-index violation does.</summary>
    public bool ConflictOnAdd { get; set; }

    public Task<A2aPushTarget?> FindAsync(A2aPushOwner owner, string configId, CancellationToken ct) =>
        Task.FromResult(Of(owner).Where(i => i.ConfigId == configId).Select(Target).FirstOrDefault());

    public Task<IReadOnlyList<A2aPushTarget>> ListAsync(A2aPushOwner owner, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<A2aPushTarget>>([.. Of(owner).Select(Target)]);

    public Task<A2aPushTarget> AddAsync(A2aPushTargetInput input, string setBy, CancellationToken ct)
    {
        if (ConflictOnAdd) throw new A2aPushConflictException(input.ConfigId, new InvalidOperationException("unique index"));
        lock (_stored) _stored.Add((input, setBy));
        return Task.FromResult(Target(input));
    }

    public Task<bool> DeleteAsync(A2aPushOwner owner, string configId, CancellationToken ct)
    {
        lock (_stored) return Task.FromResult(_stored.RemoveAll(s => Owns(owner, s.Input) && s.Input.ConfigId == configId) > 0);
    }

    public Task<IReadOnlyList<A2aPushDelivery>> DeliveriesAsync(A2aPushOwner owner, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<A2aPushDelivery>>([.. Of(owner).Select(i => new A2aPushDelivery(i.ConfigId, i.Url,
            i.Credentials is { } c ? new SecretInput($"{i.Scheme} {c.Reveal()}") : null, i.Token, Unreadable.GetValueOrDefault(i.ConfigId)))]);

    /// <summary>Removes every webhook of a task, as the conversation's delete does.</summary>
    public void Forget(string dialogId)
    {
        lock (_stored) _stored.RemoveAll(s => s.Input.DialogId == dialogId);
    }

    private List<A2aPushTargetInput> Of(A2aPushOwner owner)
    {
        lock (_stored) return [.. _stored.Select(s => s.Input).Where(i => Owns(owner, i))];
    }

    private static bool Owns(A2aPushOwner owner, A2aPushTargetInput input) =>
        input.SessionId == owner.SessionId && input.Registrant == owner.Registrant;

    private static A2aPushTarget Target(A2aPushTargetInput input) => new(input.ConfigId, input.DialogId, input.Url, input.Scheme);
}
