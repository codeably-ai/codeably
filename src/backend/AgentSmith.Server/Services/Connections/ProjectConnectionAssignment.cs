using System.Security.Claims;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: a project's connections — the run allow-list 2026-12-20-7534g mounts from. Read as the picker's
/// list; replaced as one list under <see cref="ConnectionOwnerRule"/>, written to the project's config entry alone and
/// attributed like every studio write.
/// </summary>
internal sealed class ProjectConnectionAssignment(IConfigStore store, IConnectionGrants grants, ConnectionChoices choices)
{
    public ProjectEntity? Find(string name) => store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, name));

    public ConnectionAnswer Read(ClaimsPrincipal user, string name) =>
        Find(name) is { } project ? ConnectionAnswer.Ok(choices.List(user, project.McpServers ?? [])) : ConnectionAnswer.NotFound;

    /// <summary>The owner rule's refusal for this change of the project's list, or null.</summary>
    public string? Refusal(ClaimsPrincipal user, ProjectEntity project, IReadOnlyList<string> connections)
    {
        var grant = grants.Of(user);
        return ConnectionOwnerRule.Refusal(store.GetMcpServers(), grant.Principal, grant.MayWrite, project.McpServers ?? [], connections);
    }

    public ConnectionAnswer Replace(ClaimsPrincipal user, ProjectEntity project, IReadOnlyList<string> connections, ChangeAttribution by)
    {
        store.AssignConnections(project.Id, connections, by);
        return Read(user, project.Id);
    }
}
