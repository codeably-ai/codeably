using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Services.Delegated;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: a person allows one PoC to read a delegated connection with their access, or withdraws it. Never silent:
/// only the person's own act records a consent, only for a PoC the connection is given to, and allowing connects first
/// when they hold no live grant. A personal token gives no consent.
/// 2026-12-21-09b1b: once the consent is recorded, Allow makes the first read — one message id of the slice's first folder,
/// through the data layer and so into the access log — and says when Graph refused the person the mailbox (403
/// ErrorAccessDenied), which offers Request access. Review fix 2026-12-21: recognised by the answer's structured refusal
/// code; a first read that throws is logged and answered as not refused, since the consent is already stored.
/// </summary>
internal sealed class DelegatedConsentWriter(
    DelegatedGrantStore grants, DelegatedGrantWriter connect, IAssignedConnections assigned, IConfigStore store, IDataLayer layer, TimeProvider clock,
    ILogger<DelegatedConsentWriter> logger)
{
    public async Task<DelegatedConsentOutcome> AllowAsync(ClaimsPrincipal user, PresentedCredential? credential, string connection, long pocId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.PersonalTokenId() is not null || credential?.IsIssuedHere == true)
            return new(new PocRefusal(StatusCodes.Status403Forbidden, DelegatedGrantWriter.SignInWithBrowser));
        if (DelegatedGrantWriter.Delegated(store, connection) is not { } entity) return new(PocRefusal.NotFound);
        if (!(await assigned.ForPocAsync(pocId, ct)).Any(n => ConfigNames.AreSame(n, entity.Id))) return new(PocRefusal.NotFound);
        var principal = SpecDialogOwnership.PrincipalOf(user);
        var grant = await grants.FindAsync(principal, entity.Id, ct);
        if (grant?.State != DelegatedGrantStates.Live && await connect.ConnectAsync(user, credential, entity.Id, ct) is { } refused) return new(refused);
        await grants.AddConsentAsync(principal, entity.Id, pocId, clock.GetUtcNow().UtcTicks, ct);
        return new(null, await IsMailboxRefusedAsync(user, entity, pocId, ct));
    }

    private async Task<bool> IsMailboxRefusedAsync(ClaimsPrincipal user, McpServerEntity entity, long pocId, CancellationToken ct)
    {
        var caller = DataCaller.App(pocId, SpecDialogOwnership.PrincipalOf(user), ConnectionGrants.OwnerOf(user).Name);
        var first = new DataQuery((entity.Folders ?? [MailForm.DefaultFolder])[0], [MailForm.Id], Limit: 1);
        try
        {
            return GraphMailRefusals.IsAccessDenied((await layer.QueryAsync(entity.Id, first, caller, ct)).Code);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "First read of connection {Connection} after the consent failed; answered as not refused", entity.Id);
            return false;
        }
    }

    /// <summary>Withdraws the caller's consent; false when they gave none.</summary>
    public Task<bool> WithdrawAsync(ClaimsPrincipal user, string connection, long pocId, CancellationToken ct) =>
        grants.RemoveConsentAsync(SpecDialogOwnership.PrincipalOf(user), connection, pocId, ct);
}
