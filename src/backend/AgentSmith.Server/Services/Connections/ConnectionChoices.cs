using System.Security.Claims;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: the connections a picker offers — those the caller may assign (theirs, or all with
/// connections.write) and those already assigned, each marked, by name.
/// </summary>
internal sealed class ConnectionChoices(IConfigStore store, IConnectionGrants grants)
{
    public IReadOnlyList<ConnectionChoiceView> List(ClaimsPrincipal user, IReadOnlyList<string> assigned)
    {
        var grant = grants.Of(user);
        var held = assigned.ToHashSet(ConfigNames.Comparer);
        return [.. store.GetMcpServers()
            .Select(c => View(c, held.Contains(c.Id), grant.MayWrite || c.Owner?.Principal == grant.Principal))
            .Where(v => v.Assigned || v.Assignable)
            .OrderBy(v => v.Name, ConfigNames.Comparer)];
    }

    private static ConnectionChoiceView View(McpServerEntity c, bool assigned, bool assignable) =>
        new(c.Id, c.Type, c.Mode, c.Description, c.Environment, c.Owner?.Name, assigned, assignable);
}
