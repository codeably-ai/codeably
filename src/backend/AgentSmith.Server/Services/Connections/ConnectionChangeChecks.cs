using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: the two whole-document writers of the connection catalogue ask the studio's questions too — a
/// revert of a connection change and an import carrying connections need connections.write, a revert or import that
/// adds connections to a project follows <see cref="ConnectionOwnerRule"/>, and neither removes a connection a PoC holds.
/// Each answers the refusal as (status, sentence), or null.
/// </summary>
public sealed class ConnectionChangeChecks(IConnectionGrants grants, ConnectionHoldRefusal holds, ConfigDocJson json)
{
    private const string NeedsWrite = $"Changing the connection catalogue needs {ConnectionOwnerRule.WritePermission}. Nothing was changed.";

    public async Task<(int Status, string Error)?> RevertAsync(ClaimsPrincipal user, IConfigStore store, string changeId, CancellationToken ct)
    {
        if (store.GetChanges().FirstOrDefault(c => c.Id == changeId) is not { } change) return null;
        var grant = grants.Of(user);
        if (change.EntityType == ConfigEntityType.McpServer)
            return !grant.MayWrite ? (StatusCodes.Status403Forbidden, NeedsWrite)
                : change.BeforeJson is null && await holds.RefusalAsync([change.EntityId], ct) is { } held ? (StatusCodes.Status409Conflict, held) : null;
        if (change.EntityType != ConfigEntityType.Project || Connections(change.BeforeJson) is not { } after) return null;
        return Owner(store, grant, change.EntityId, after);
    }

    public async Task<(int Status, string Error)?> ImportAsync(
        ClaimsPrincipal user, IConfigStore store, IReadOnlyList<DecomposedConfigDoc> docs, CancellationToken ct)
    {
        var grant = grants.Of(user);
        var imported = docs.Where(d => d.Type == ConfigDocTypes.McpServer).Select(d => d.Id).ToHashSet(ConfigNames.Comparer);
        if (imported.Count > 0 && !grant.MayWrite) return (StatusCodes.Status403Forbidden, NeedsWrite);
        var dropped = store.GetMcpServers().Select(c => c.Id).Where(id => !imported.Contains(id)).ToList();
        if (await holds.RefusalAsync(dropped, ct) is { } held) return (StatusCodes.Status409Conflict, held);
        return docs.Where(d => d.Type == ConfigDocTypes.Project)
            .Select(d => Connections(d.Doc) is { } after ? Owner(store, grant, d.Id, after) : null)
            .FirstOrDefault(r => r is not null);
    }

    private static (int, string)? Owner(IConfigStore store, ConnectionGrant grant, string project, IReadOnlyList<string> after)
    {
        var before = store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, project))?.McpServers ?? [];
        return ConnectionOwnerRule.Refusal(store.GetMcpServers(), grant.Principal, grant.MayWrite, before, after) is { } refused
            ? (StatusCodes.Status403Forbidden, refused) : null;
    }

    private IReadOnlyList<string>? Connections(string? doc) =>
        string.IsNullOrWhiteSpace(doc) ? null : JsonSerializer.Deserialize<RawProjectEntry>(doc, json.Options)?.McpServers;
}
