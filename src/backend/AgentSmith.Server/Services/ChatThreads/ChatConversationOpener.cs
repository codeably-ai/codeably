using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: <c>/spec &lt;project&gt; [ticket]</c> in a thread. It opens nothing yet: the thread is linked to a
/// dialog id minted here, and the person's next message there opens the conversation, as the first message does on the
/// dashboard. No spec-dialog session is opened on the chat platform any more.
/// 2026-12-06-d153d: the front desk's open_conversation links the same way and opens the conversation at once with the
/// person's own words. This is the one place a thread link is written.
/// 2026-12-07-a771d: a /spec that carries text after the project and ticket opens at once with that text, the same way.
/// 2026-12-07-a771a: the installation's name opens the codeably admin conversation — for a person holding the admin
/// assistant, in a direct message only, without a ticket. Anything else is one line and no link; the messages route
/// still decides.
/// 2026-12-08-db59: a ticket the project's tracker does not return links nothing and opens nothing.
/// 2026-12-08-1ff0: the admin conversation opens only through <see cref="OpenAdminNowAsync"/>, the front desk's
/// tool for a configuration question or change in plain text; /spec names projects only, so no person types it.
/// 2026-12-08-c513a: a /spec that opens at once with text shows the busy sign until the conversation's first answer.
/// </summary>
internal sealed class ChatConversationOpener(
    ChatConversationCalls calls, ChatThreadPerson persons, ChatThreadLinks links, SpecDialogScopeResolver scopes,
    SpecDialogReplyComposer composer, ChatThreadAdapters threads, ChatThreadReplies replies, TimeProvider clock,
    ProjectAccess access, ChatTicketCheck tickets, ChatBusy? busy = null)
{
    public async Task OpenAsync(ChatThreadMessage message, SpecOpenCommand command, CancellationToken ct)
    {
        var thread = new ChatThread(message.Platform, message.ChannelId, message.ThreadId, message.UserId,
            threads.ReplyEndpointFor(message.Platform, message.ChannelId));
        if (!calls.IsAvailable)
        {
            await threads.PostAsync(thread, replies.ApiOff(), ct);
            return;
        }
        if (await persons.ResolveAsync(thread, message.Account, message.IsDirectMessage, ct) is not { } person) return;
        if (command is { Project: { } project, Text: { } text })
        {
            if (busy is not null) await busy.MarkAsync(thread, message.MessageId, ct);
            var said = await OpenNowAsync(thread, person, project, command.TicketId, text, message.IsDirectMessage, ct);
            if (busy is not null && await links.ForThreadAsync(thread.Platform, thread.ThreadId!, ct) is null)
                await busy.ClearAsync(thread, ct);
            await threads.PostAsync(thread, said, ct);
            return;
        }
        var (link, refusal) = await LinkAsync(thread, person, command.Project, command.TicketId, message.IsDirectMessage,
            installation: false, ct);
        await threads.PostAsync(thread, link is null ? refusal! : replies.NextMessageOpens(link.Project), ct);
    }

    /// <summary>2026-12-06-d153d: links the thread and opens its conversation as <paramref name="person"/> with
    /// <paramref name="text"/> as the first message; what happened, in a line. A refused open leaves the thread unlinked.</summary>
    public Task<string> OpenNowAsync(ChatThread thread, ClaimsPrincipal person, string project, string? ticketId,
        string text, bool isDirectMessage, CancellationToken ct) =>
        OpenNowAsync(thread, person, project, ticketId, text, isDirectMessage, installation: false, ct);

    /// <summary>2026-12-08-1ff0: the codeably admin conversation, opened as <paramref name="person"/> with
    /// <paramref name="text"/> — the front desk's way in, for a question about or a change to the configuration.</summary>
    public Task<string> OpenAdminNowAsync(ChatThread thread, ClaimsPrincipal person, string text, bool isDirectMessage,
        CancellationToken ct) =>
        OpenNowAsync(thread, person, InstallationScope.Name, null, text, isDirectMessage, installation: true, ct);

    private async Task<string> OpenNowAsync(ChatThread thread, ClaimsPrincipal person, string project, string? ticketId,
        string text, bool isDirectMessage, bool installation, CancellationToken ct)
    {
        if (!calls.IsAvailable) return replies.ApiOff();
        var (link, refusal) = await LinkAsync(thread, person, project, ticketId, isDirectMessage, installation, ct);
        if (link is null) return refusal!;
        var answer = await calls.OpenAsync(person, link, text, ct);
        if (answer.Outcome == ChatToolOutcome.Done) return replies.Opened(link.Project);
        await links.RemoveUnboundAsync(link, ct);
        return answer.Outcome == ChatToolOutcome.NotOwner ? replies.NotOwner() : replies.Refused(answer.Detail);
    }

    private async Task<(ChatThreadLink? Link, string? Refusal)> LinkAsync(ChatThread thread, ClaimsPrincipal person,
        string? project, string? ticketId, bool isDirectMessage, bool installation, CancellationToken ct)
    {
        if (await links.ForThreadAsync(thread.Platform, thread.ThreadId!, ct) is { } linked
            && !await links.FreeIfClosedAsync(linked, ct))
            return (null, isDirectMessage ? replies.AlreadyLinkedInDirectMessage(linked.Project) : replies.AlreadyLinked());
        if (installation)
        {
            if (!access.SeesInstallation(person)) return (null, replies.AdminOnly());
            if (!isDirectMessage) return (null, replies.AdminInDirectMessage());
            ticketId = null;
        }
        switch (scopes.Resolve(project, installation))
        {
            case ScopeChoiceRequired choice:
                return (null, composer.ComposeChoiceRequired(choice.Projects).In(SpecDialogMarkup.ChatMrkdwn));
            case ScopeUnknownProject unknown:
                return (null, composer.ComposeUnknownProject(unknown.Requested, unknown.Projects).In(SpecDialogMarkup.ChatMrkdwn));
            case ScopeResolved resolved:
                return await LinkResolvedAsync(thread, person, resolved.Scope.Project, ticketId, ct);
            default:
                throw new InvalidOperationException("Unhandled scope resolution");
        }
    }

    private async Task<(ChatThreadLink? Link, string? Refusal)> LinkResolvedAsync(
        ChatThread thread, ClaimsPrincipal person, string project, string? ticketId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(ticketId)
            && await tickets.CheckAsync(person, project, ticketId, ct) is var answer and not ChatTicketAnswer.Exists)
            return (null, answer == ChatTicketAnswer.NoAccess ? replies.NoProjectAccess(project) : replies.UnknownTicket(project, ticketId));
        var link = Link(thread, person, project, ticketId);
        return await links.AddAsync(link, ct) ? (link, null) : (null, replies.AlreadyLinked());
    }

    private ChatThreadLink Link(ChatThread thread, ClaimsPrincipal person, string project, string? ticketId) => new()
    {
        Platform = thread.Platform, ChannelId = thread.ChannelId, ThreadId = thread.ThreadId!,
        ReplyEndpoint = thread.ReplyEndpoint, DialogId = Guid.NewGuid().ToString("N"), Project = project,
        TicketId = ticketId, LinkedBy = SpecDialogOwnership.PrincipalOf(person), LinkedAt = clock.GetUtcNow(),
    };
}
