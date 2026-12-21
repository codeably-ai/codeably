using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.SignIn;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: what the PoC sign-in page asks before it signs a person in — for each delegated mail connection given to
/// the PoC that the person has not allowed it yet: the PoC, its makers (owner first), the connection and the mailbox. A
/// person the PoC does not admit is asked nothing: their sign-in is refused anyway, and the prompt would name its makers.
/// </summary>
internal sealed class PocConsentPrompts(
    IServiceScopeFactory scopes, IAssignedConnections assigned, IPocSignInAdmission admission, DelegatedGrantStore grants, IConfigStore store)
{
    public async Task<IReadOnlyList<PocConsentPromptView>?> ForAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var poc = await scope.ServiceProvider.GetRequiredService<PocRepository>().FindAsync(pocId, ct);
        if (poc is null || poc.LiveName is null) return null;
        var viewer = scope.ServiceProvider.GetRequiredService<PocSignInPerson>().Of(pocId, user);
        if (await admission.RefusalAsync(viewer, ct) is not null) return [];
        var makers = new[] { poc.OwnerName }.Concat(poc.Makers.Select(m => m.Name)).Distinct(StringComparer.Ordinal).ToList();
        var catalog = store.GetMcpServers();
        var prompts = new List<PocConsentPromptView>();
        foreach (var name in await assigned.ForPocAsync(pocId, ct))
            if (catalog.FirstOrDefault(c => ConfigNames.AreSame(c.Id, name)) is { Type: ConnectionTypes.Mail, Mode: ConnectionModes.Delegated } mail
                && !await grants.HasConsentAsync(viewer.Principal, mail.Id, pocId, ct))
                prompts.Add(new PocConsentPromptView(poc.Id, poc.Title, makers, mail.Id, Mailbox(mail, viewer)));
        return prompts;
    }

    private static string Mailbox(McpServerEntity mail, PocSignInViewer viewer) =>
        string.IsNullOrWhiteSpace(mail.Mailbox) ? viewer.Email ?? viewer.Name : mail.Mailbox.Trim();
}
