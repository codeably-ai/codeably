using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: whether an admin draft may be applied over the connection catalogue — the run's own check
/// (<see cref="ConnectionChangesApproval"/>), asked before any run starts, and the one only the server can ask: a draft
/// deleting a connection a PoC holds is refused naming the PoCs.
/// </summary>
public sealed class ConnectionDraftApproval(ConnectionChangesApproval approval, ConnectionHoldRefusal holds)
{
    public async Task<string?> RefusalAsync(IReadOnlyList<ConfigChangeItem> changes, ConnectionGrant? grant, CancellationToken ct) =>
        approval.Refusal(changes, grant?.Principal ?? string.Empty, grant?.MayWrite == true)
        ?? await holds.RefusalAsync(changes
            .Where(c => c.Operation == ConfigChangeItem.Delete
                && string.Equals(c.Kind, ConnectionChangesApproval.ConnectionsKind, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Id), ct);
}
