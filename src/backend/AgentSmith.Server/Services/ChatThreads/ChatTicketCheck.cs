using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-db59: whether a project's tracker returns the ticket a chat open names, asked before the thread is linked,
/// so a ticket that is not there opens nothing and the thread hears why at once. The binder is the one reader of a
/// ticket for a conversation; a tracker that fails answers the same as a ticket it does not have.
/// </summary>
internal sealed class ChatTicketCheck(IConfigurationLoader configLoader, TicketConversationBinder binder)
{
    public async Task<bool> ExistsAsync(string project, string ticketId, CancellationToken ct) =>
        configLoader.LoadConfig(DispatcherDefaults.ConfigPath).Projects.TryGetValue(project, out var resolved)
        && await binder.BindingForAsync(resolved, ticketId, ct) is not null;
}
