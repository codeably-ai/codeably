using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534c: whether a caller may read a connection at all, before any query is looked at. Assigned: an app reads
/// only what its token's PoC was given (PocConnections) — a project's assignment serves agents in runs only; an agent reads
/// what its PoC or its run's project was given. Technical: a delegated connection is read by no one here (7534d widens
/// this). Approved: an agent only when the connection's approved_agents names its catalog id or its provider.
/// </summary>
public sealed class DataAccessRule(IAssignedConnections assigned, IConfigStore store)
{
    public async Task<string?> RefusalAsync(McpServerEntity connection, DataCaller caller, CancellationToken ct)
    {
        if (!await IsAssignedAsync(connection.Id, caller, ct))
            return caller.IsAgent
                ? $"Connection '{connection.Id}' is not assigned to this agent's PoC or project (the PoC's connections, or projects.{caller.Project}.mcp_servers)."
                : $"Connection '{connection.Id}' is not assigned to PoC {caller.PocId}; an app reads only its own PoC's connections.";
        if (connection.Mode != ConnectionModes.Technical)
            return $"Connection '{connection.Id}' is {connection.Mode} (mcp_servers.{connection.Id}.mode); the data layer reads technical connections only.";
        if (caller.IsAgent && !IsApproved(connection, caller))
            return $"Agent '{caller.AgentId ?? "unknown"}' ({caller.AgentProvider ?? "no provider"}) is not approved to read connection '{connection.Id}' (mcp_servers.{connection.Id}.approved_agents).";
        return null;
    }

    private async Task<bool> IsAssignedAsync(string name, DataCaller caller, CancellationToken ct)
    {
        if (caller.PocId is { } pocId) return (await assigned.ForPocAsync(pocId, ct)).Any(n => ConfigNames.AreSame(n, name));
        if (!caller.IsAgent || string.IsNullOrWhiteSpace(caller.Project)) return false;
        var project = store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, caller.Project));
        return (project?.McpServers ?? []).Any(n => ConfigNames.AreSame(n, name));
    }

    public static bool IsApproved(McpServerEntity connection, DataCaller caller) =>
        (connection.ApprovedAgents ?? []).Any(a =>
            (caller.AgentId is not null && ConfigNames.AreSame(a, caller.AgentId))
            || (caller.AgentProvider is not null && ConfigNames.AreSame(a, caller.AgentProvider)));
}
