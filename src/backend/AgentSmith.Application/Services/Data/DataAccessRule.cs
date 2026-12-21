using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534c: whether a caller may read a connection at all, before any query is looked at. Assigned: an app reads
/// only what its token's PoC was given (PocConnections) — a project's assignment serves agents in runs only; an agent reads
/// what its PoC or its run's project was given. Mode: a technical connection reads with its own credential; 2026-12-20-7534d:
/// a delegated one is a mail connection, read by an app only for a person with a live grant who consented for this PoC, and
/// an agent gets its form (describe) only. Approved: an agent only when the connection's approved_agents names its catalog
/// id or its provider. 2026-12-21-09b1a: a technical mail connection reads only while its last scope Test found it scoped and
/// still holds its fingerprint.
/// </summary>
public sealed class DataAccessRule(
    IAssignedConnections assigned, IConfigStore store, IDelegatedAccess delegated, IConnectionScopeTests scopes, MailScopeFingerprint fingerprints)
{
    public async Task<string?> RefusalAsync(McpServerEntity connection, DataCaller caller, string action, CancellationToken ct)
    {
        if (!await IsAssignedAsync(connection.Id, caller, ct))
            return caller.IsAgent
                ? $"Connection '{connection.Id}' is not assigned to this agent's PoC or project (the PoC's connections, or projects.{caller.Project}.mcp_servers)."
                : $"Connection '{connection.Id}' is not assigned to PoC {caller.PocId}; an app reads only its own PoC's connections.";
        if (await ModeRefusalAsync(connection, caller, action, ct) is { } mode) return mode;
        if (caller.IsAgent && !IsApproved(connection, caller))
            return $"Agent '{caller.AgentId ?? "unknown"}' ({caller.AgentProvider ?? "no provider"}) is not approved to read connection '{connection.Id}' (mcp_servers.{connection.Id}.approved_agents).";
        return null;
    }

    private async Task<string?> ModeRefusalAsync(McpServerEntity connection, DataCaller caller, string action, CancellationToken ct)
    {
        var id = connection.Id;
        if (connection.Mode == ConnectionModes.Technical)
            return connection.Type == ConnectionTypes.Mail ? await ScopeRefusalAsync(connection, ct) : null;
        if (connection.Mode != ConnectionModes.Delegated || connection.Type != ConnectionTypes.Mail)
            return $"Connection '{id}' is {connection.Mode} (mcp_servers.{id}.mode); the data layer reads technical connections, and delegated ones of type mail.";
        if (caller.IsAgent)
            return action == DataAccessWords.Describe ? null : $"Connection '{id}' is delegated: it reads with a person's own access, so an agent gets its form (describe) only.";
        return await delegated.RefusalAsync(caller.Principal ?? string.Empty, id, caller.PocId ?? 0, ct);
    }

    private async Task<string?> ScopeRefusalAsync(McpServerEntity connection, CancellationToken ct)
    {
        var id = connection.Id;
        var test = await scopes.LatestAsync(id, ct);
        if (test is null)
            return $"Connection '{id}' reads a mailbox app-only and has not been tested: run its scope Test (Test in the connection's drawer) to show the app reaches that mailbox only.";
        if (test.Fingerprint != fingerprints.Of(connection))
            return $"Connection '{id}' changed since its scope Test (tenant, client_id, mailbox, probe_mailbox or auth): run its Test again.";
        return test.State == ConnectionScopeStates.Scoped ? null
            : $"Connection '{id}' is not scoped: its last scope Test found it {test.State}. Fix the Exchange scope and run its Test again.";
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
