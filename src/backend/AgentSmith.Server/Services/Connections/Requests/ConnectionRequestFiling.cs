using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Audience;
using AgentSmith.Server.Services.Pocs.SignIn;

namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>
/// 2026-12-21-09b1b: Request access to a delegated connection's mailbox. Filed only when the connection is delegated mail with
/// a named mailbox, given to a PoC that admits the person, and codeably's own refusal of their read stands; then the admin's
/// steps are written for their address and the slice's folders, one open request per connection and person. An address or
/// folder the steps refuse still files the request, its steps the one comment line naming why there are none. Every other
/// case files nothing and gets the same answer, so the route tells nobody what a connection or a PoC holds.
/// </summary>
internal sealed class ConnectionRequestFiling(
    IConfigStore store, IAssignedConnections assigned, PocRepository pocs, IPocSignInAdmission admission, PocSignInPerson people,
    MailboxRefusals refusals, ConnectionRequestSteps steps, ConnectionAccessRequestRepository requests, TimeProvider clock)
{
    /// <summary>Files the request when it is one; true when it was stored (the caller's answer never says).</summary>
    public async Task<bool> FileAsync(ClaimsPrincipal user, string connection, ConnectionAccessAsk? ask, CancellationToken ct)
    {
        var entity = store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, connection?.Trim()));
        if (entity is not { Type: ConnectionTypes.Mail, Mode: ConnectionModes.Delegated, Mailbox: { Length: > 0 } mailbox }) return false;
        if (ask?.Poc is not { } pocId || !(await assigned.ForPocAsync(pocId, ct)).Any(n => ConfigNames.AreSame(n, entity.Id))) return false;
        if (await pocs.FindAsync(pocId, ct) is not { LiveName: not null } poc) return false;
        var viewer = people.Of(poc.Id, user);
        if (await admission.RefusalAsync(viewer, ct) is not null) return false;
        if (!await refusals.StandsAsync(viewer.Principal, entity.Id, ct)) return false;
        var written = steps.Mailbox(mailbox, entity.Folders ?? [MailForm.DefaultFolder], viewer.Email ?? string.Empty, poc.Id, poc.Title);
        return await requests.AddOpenAsync(new ConnectionAccessRequest
        {
            Connection = entity.Id, Mailbox = mailbox, Principal = viewer.Principal, Name = PocAudienceText.Fitted(viewer.Name),
            PocId = poc.Id, Steps = written.Text ?? $"# {written.Refusal}", AtTicks = clock.GetUtcNow().UtcTicks,
        }, ct);
    }
}
