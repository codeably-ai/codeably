using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: <c>/spec &lt;project&gt; [ticket]</c> in a thread. It opens nothing yet: the thread is linked to a
/// dialog id minted here, and the person's next message there opens the conversation, as the first message does on the
/// dashboard. No spec-dialog session is opened on the chat platform any more.
/// </summary>
internal sealed class ChatConversationOpener(
    ChatConversationCalls calls, ChatThreadPerson persons, ChatThreadLinks links, SpecDialogScopeResolver scopes,
    SpecDialogReplyComposer composer, ChatThreadAdapters threads, ChatThreadReplies replies, TimeProvider clock)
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
        await threads.PostAsync(thread, await LinkAsync(thread, person, command, ct), ct);
    }

    private async Task<string> LinkAsync(ChatThread thread, ClaimsPrincipal person, SpecOpenCommand command, CancellationToken ct)
    {
        if (await links.ForThreadAsync(thread.Platform, thread.ThreadId!, ct) is { } linked
            && !await links.FreeIfClosedAsync(linked, ct)) return replies.AlreadyLinked();
        switch (scopes.Resolve(command.Project))
        {
            case ScopeChoiceRequired choice:
                return composer.ComposeChoiceRequired(choice.Projects).In(SpecDialogMarkup.ChatMrkdwn);
            case ScopeUnknownProject unknown:
                return composer.ComposeUnknownProject(unknown.Requested, unknown.Projects).In(SpecDialogMarkup.ChatMrkdwn);
            case ScopeResolved resolved:
                var project = resolved.Scope.Project;
                return await links.AddAsync(Link(thread, person, project, command.TicketId), ct)
                    ? replies.NextMessageOpens(project)
                    : replies.AlreadyLinked();
            default:
                throw new InvalidOperationException("Unhandled scope resolution");
        }
    }

    private ChatThreadLink Link(ChatThread thread, ClaimsPrincipal person, string project, string? ticketId) => new()
    {
        Platform = thread.Platform, ChannelId = thread.ChannelId, ThreadId = thread.ThreadId!,
        ReplyEndpoint = thread.ReplyEndpoint, DialogId = Guid.NewGuid().ToString("N"), Project = project,
        TicketId = ticketId, LinkedBy = SpecDialogOwnership.PrincipalOf(person), LinkedAt = clock.GetUtcNow(),
    };
}
