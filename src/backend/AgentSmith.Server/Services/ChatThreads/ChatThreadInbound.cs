using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: what is written or clicked in a linked thread reaches its conversation as the person who did it,
/// through the operator MCP tools. The conversation's dialog id is read from its session each time, so a resume keeps
/// the thread; before it is found, the first message opens it under the dialog id minted by /spec.
/// 2026-12-08-c513a: a message sent on shows the busy sign until the conversation's answer is mirrored; one answered
/// here with a line instead takes it off again.
/// </summary>
internal sealed class ChatThreadInbound(
    ChatConversationCalls calls, ChatThreadPerson persons, ChatThreadLinks links, ChatThreadMirror mirror,
    ChatThreadAdapters threads, ChatThreadReplies replies, ChatBusy? busy = null)
{
    public async Task MessageAsync(ChatThreadLink link, ChatThreadMessage message, CancellationToken ct)
    {
        var thread = ChatThreadMirror.ThreadOf(link);
        if (!calls.IsAvailable)
        {
            await threads.PostAsync(thread, replies.ApiOff(), ct);
            return;
        }
        if (await persons.ResolveAsync(thread, message.Account, message.IsDirectMessage, ct) is not { } person) return;
        if (busy is not null) await busy.MarkAsync(thread, message.MessageId, ct);
        var source = new ChatThreadSource(link.Platform, link.ThreadId);
        var answer = await DialogAsync(link, ct) switch
        {
            { Closed: true } => null,
            { DialogId: { } dialogId } => await calls.SendAsync(person, dialogId, message.Text, source, ct),
            _ when SpecDialogOwnership.PrincipalOf(person) != link.LinkedBy => new ChatToolAnswer(ChatToolOutcome.NotOwner),
            _ => await calls.OpenAsync(person, link, message.Text, ct),
        };
        if (answer?.Outcome != ChatToolOutcome.Done && busy is not null) await busy.ClearAsync(thread, ct);
        await TellAsync(thread, answer, ct);
    }

    public async Task ClickAsync(ChatThreadLink link, ChatThreadClick click, CancellationToken ct)
    {
        var thread = ChatThreadMirror.ThreadOf(link);
        if (await persons.ResolveAsync(thread, click.Account, offered: false, ct) is not { } person) return;
        var dialog = await DialogAsync(link, ct);
        var answer = dialog.Closed ? null : await calls.AnswerAsync(person, dialog.DialogId ?? link.DialogId,
            click.QuestionId, click.Answer, new ChatThreadSource(link.Platform, link.ThreadId), ct);
        await TellAsync(thread, answer, ct);
    }

    // Bound: the session's dialog now, or closed. Unbound: the minted dialog once its conversation is there, else none yet.
    private async Task<(string? DialogId, bool Closed)> DialogAsync(ChatThreadLink link, CancellationToken ct)
    {
        if (link.SessionId is { } sessionId)
            return await links.CurrentDialogAsync(sessionId, ct) is { } current ? (current, false) : (null, true);
        if (await links.ForDialogAsync(link.DialogId, ct) is not { Link.SessionId: not null } target) return (null, false);
        await mirror.AnnounceAsync(target, link.DialogId, ct);
        return (link.DialogId, false);
    }

    private Task TellAsync(ChatThread thread, ChatToolAnswer? answer, CancellationToken ct) => answer?.Outcome switch
    {
        null => threads.PostAsync(thread, replies.Closed(), ct),
        ChatToolOutcome.Done => Task.CompletedTask,
        ChatToolOutcome.NotOwner => threads.PostAsync(thread, replies.NotOwner(), ct),
        ChatToolOutcome.Unavailable => threads.PostAsync(thread, replies.ApiOff(), ct),
        _ => threads.PostAsync(thread, replies.Refused(answer.Detail), ct),
    };
}
