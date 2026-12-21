using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: a person allows one PoC to read a delegated connection with their access, or withdraws it. Never silent:
/// only the person's own act records a consent, only for a PoC the connection is given to, and allowing connects first
/// when they hold no live grant. A personal token gives no consent.
/// </summary>
internal sealed class DelegatedConsentWriter(
    DelegatedGrantStore grants, DelegatedGrantWriter connect, IAssignedConnections assigned, IConfigStore store, TimeProvider clock)
{
    public async Task<PocRefusal?> AllowAsync(ClaimsPrincipal user, PresentedCredential? credential, string connection, long pocId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.PersonalTokenId() is not null || credential?.IsIssuedHere == true)
            return new PocRefusal(StatusCodes.Status403Forbidden, DelegatedGrantWriter.SignInWithBrowser);
        if (DelegatedGrantWriter.Delegated(store, connection) is not { } entity) return PocRefusal.NotFound;
        if (!(await assigned.ForPocAsync(pocId, ct)).Any(n => ConfigNames.AreSame(n, entity.Id))) return PocRefusal.NotFound;
        var principal = SpecDialogOwnership.PrincipalOf(user);
        var grant = await grants.FindAsync(principal, entity.Id, ct);
        if (grant?.State != DelegatedGrantStates.Live && await connect.ConnectAsync(user, credential, entity.Id, ct) is { } refused) return refused;
        await grants.AddConsentAsync(principal, entity.Id, pocId, clock.GetUtcNow().UtcTicks, ct);
        return null;
    }

    /// <summary>Withdraws the caller's consent; false when they gave none.</summary>
    public Task<bool> WithdrawAsync(ClaimsPrincipal user, string connection, long pocId, CancellationToken ct) =>
        grants.RemoveConsentAsync(SpecDialogOwnership.PrincipalOf(user), connection, pocId, ct);
}
