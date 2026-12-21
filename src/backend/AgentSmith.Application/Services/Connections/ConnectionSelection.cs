using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Connections;

/// <summary>
/// 2026-12-20-7534g: which connections an agent may read for a project — a function of project and agent alone, callable
/// without a run (a design turn and the deploy follow ask it with the preset's agent): the project's assigned connections
/// that are technical and whose approved_agents name the agent. Each one left out comes back with why.
/// </summary>
public sealed class ConnectionSelection(IConfigStore store)
{
    public ConnectionChoice Select(string? project, string? agentId, string? agentProvider)
    {
        var assigned = store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, project))?.McpServers ?? [];
        var catalog = store.GetMcpServers();
        var caller = DataCaller.Agent(null, null, project, agentId, agentProvider);
        var mounted = new List<McpServerEntity>();
        var skipped = new List<string>();
        foreach (var name in assigned)
        {
            var entity = catalog.FirstOrDefault(c => ConfigNames.AreSame(c.Id, name));
            var why = entity is null ? $"Connection '{name}' is assigned to project '{project}' but not in the catalog (mcp_servers)."
                : entity.Mode != ConnectionModes.Technical ? $"Connection '{entity.Id}' is {entity.Mode}; a run reads only technical connections."
                : !DataAccessRule.IsApproved(entity, caller) ? $"Connection '{entity.Id}' does not approve agent '{agentId ?? agentProvider}' (mcp_servers.{entity.Id}.approved_agents)."
                : null;
            if (why is null) mounted.Add(entity!);
            else skipped.Add(why);
        }
        return new ConnectionChoice(mounted, skipped);
    }
}

/// <summary>2026-12-20-7534g: the connections an agent may read, and a sentence for each one left out.</summary>
public sealed record ConnectionChoice(IReadOnlyList<McpServerEntity> Mounted, IReadOnlyList<string> Skipped)
{
    /// <summary>2026-12-20-7534i: only the connections of <paramref name="environment"/>, compared trimmed and case-insensitive;
    /// each other one is skipped with why.</summary>
    public ConnectionChoice InEnvironment(string environment)
    {
        bool Matches(McpServerEntity c) => string.Equals(c.Environment?.Trim(), environment.Trim(), StringComparison.OrdinalIgnoreCase);
        return new([.. Mounted.Where(Matches)], [.. Skipped, .. Mounted.Where(c => !Matches(c)).Select(c =>
            $"Connection '{c.Id}' is of environment '{c.Environment}', not '{environment.Trim()}'.")]);
    }
}
