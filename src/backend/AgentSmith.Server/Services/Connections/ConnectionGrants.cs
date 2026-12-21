using System.Security.Claims;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: what a caller holds over the connection catalogue — connections.write, held globally (everyone when
/// nothing is enforced), and who they are as a connection's owner.
/// </summary>
internal sealed class ConnectionGrants(ProjectAccess access) : IConnectionGrants
{
    private static readonly string[] Write = [Permissions.ConnectionsWrite];

    public bool MayWrite(ClaimsPrincipal user) => !access.Enforcing || access.HoldsEverywhere(user, Write);

    public ConnectionGrant Of(ClaimsPrincipal user) => new(SpecDialogOwnership.PrincipalOf(user), MayWrite(user));

    /// <summary>The caller as a connection's owner — the creator of a connection that names none.</summary>
    public static ConnectionOwner OwnerOf(ClaimsPrincipal user)
    {
        var principal = SpecDialogOwnership.PrincipalOf(user);
        return new ConnectionOwner(principal, DisplayName.Of(user) ?? user.Identity?.Name ?? principal);
    }
}
