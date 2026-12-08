using System.Security.Claims;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-db59: whether a project's tracker returns the ticket a chat open names, asked before the thread is linked,
/// so a ticket that is not there opens nothing and the thread hears why at once. The binder is the one reader of a
/// ticket for a conversation; a tracker that fails answers the same as a ticket it does not have. The person's
/// dialog.write in the project is asked FIRST, by the rule the messages route admits with: without it the tracker is
/// never asked, so the answer cannot tell anyone whether a ticket exists in a project they may not open.
/// </summary>
internal sealed class ChatTicketCheck(
    IConfigurationLoader configLoader, TicketConversationBinder binder, ProjectAccess access)
{
    private static readonly string[] Write = [Permissions.DialogWrite];

    public async Task<ChatTicketAnswer> CheckAsync(
        ClaimsPrincipal person, string project, string ticketId, CancellationToken ct)
    {
        if (access.Enforcing && !access.HoldsIn(person, Write, project)) return ChatTicketAnswer.NoAccess;
        if (!configLoader.LoadConfig(DispatcherDefaults.ConfigPath).Projects.TryGetValue(project, out var resolved))
            return ChatTicketAnswer.Missing;
        return await binder.BindingForAsync(resolved, ticketId, ct) is null ? ChatTicketAnswer.Missing : ChatTicketAnswer.Exists;
    }
}
