using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using System.Text.Json;

namespace AgentSmith.Application.Services.Admin;

/// <summary>
/// 2026-12-20-7534b: the admin assistant's drafts reach the connection catalogue only like the studio does — a change
/// of an mcp-servers entity needs connections.write besides admin.assistant, and a project change that adds connections
/// to the project follows <see cref="ConnectionOwnerRule"/>. Apply refuses with this line before a run starts, and the
/// config run refuses with it again, as <see cref="SecretValuesApproval"/> does.
/// </summary>
public sealed class ConnectionChangesApproval(IConfigStore store)
{
    public const string ConnectionsKind = "mcp-servers";
    private const string ProjectsKind = "projects";

    /// <summary>The refusal naming the items, or null when nothing in the draft needs connections.write.</summary>
    public string? Refusal(IReadOnlyList<ConfigChangeItem> changes, string principal, bool mayWriteConnections)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (mayWriteConnections) return null;
        var connections = changes.Where(c => Is(c, ConnectionsKind)).Select(c => $"{c.Operation} {c.Kind}/{c.Id}").ToList();
        if (connections.Count > 0)
            return $"Changing a connection ({string.Join(", ", connections)}) needs the {ConnectionOwnerRule.WritePermission} "
                + $"permission besides admin.assistant, and whoever applies it here does not hold it. Nothing was applied.";
        return changes.Where(c => Is(c, ProjectsKind) && c.Operation == ConfigChangeItem.Upsert)
            .Select(c => ProjectRefusal(c, principal)).FirstOrDefault(r => r is not null);
    }

    private string? ProjectRefusal(ConfigChangeItem item, string principal)
    {
        var after = string.IsNullOrWhiteSpace(item.Document) ? null
            : JsonSerializer.Deserialize<ProjectEntity>(item.Document, ConfigEntityJson.Options)?.McpServers;
        if (after is null) return null;
        var before = store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, item.Id))?.McpServers ?? [];
        return ConnectionOwnerRule.Refusal(store.GetMcpServers(), principal, false, before, after);
    }

    private static bool Is(ConfigChangeItem item, string kind) => string.Equals(item.Kind, kind, StringComparison.OrdinalIgnoreCase);
}
