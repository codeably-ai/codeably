using System.Security.Claims;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.Connections;

/// <summary>2026-12-20-7534b: what a caller holds over the connection catalogue (<see cref="ConnectionGrants"/>).</summary>
public interface IConnectionGrants
{
    /// <summary>Whether the caller holds connections.write, globally.</summary>
    bool MayWrite(ClaimsPrincipal user);

    /// <summary>The caller's principal, compared with a connection's owner, and <see cref="MayWrite"/>.</summary>
    ConnectionGrant Of(ClaimsPrincipal user);
}
