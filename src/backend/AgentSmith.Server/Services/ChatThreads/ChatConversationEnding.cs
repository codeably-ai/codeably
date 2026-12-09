using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-8126b: ends what a chat thread shows. The link goes — a direct message, one thread for good, is free for a
/// new /spec — and the conversation itself stays open on the dashboard, where it can be continued or deleted. Ended by
/// the person who linked the thread, or by someone who may write into the conversation: reach it and hold dialog.write
/// in its project, as the messages route admits a writer. While the conversation waits on a question, a bare end word is
/// the answer; only "/spec end" ends it then.
/// </summary>
internal sealed class ChatConversationEnding(
    ChatThreadPerson persons, ChatThreadLinks links, ChatThreadAdapters threads, ChatThreadReplies replies,
    SpecDialogOwnership ownership, DialogMessageScope writers, SpecDialogPendingQuestions questions)
{
    internal const string Ended = "Ended in chat";

    /// <summary>Whether the linked conversation waits on a question this process holds — a bare end word answers it.</summary>
    public bool WaitsOnAnswer(ChatThreadLink link) => link.SessionId is { } sessionId && questions.TryPeek(sessionId, out _);

    public async Task EndAsync(ChatThreadLink link, ChatThreadMessage message, CancellationToken ct)
    {
        var thread = ChatThreadMirror.ThreadOf(link);
        if (await persons.ResolveAsync(thread, message.Account, message.IsDirectMessage, ct) is not { } person) return;
        // One retry: a link read unbound may have been bound since, and is removed only as it now is.
        for (var current = link; current is not null; current = await links.ForThreadAsync(link.Platform, link.ThreadId, ct))
        {
            if (!await MayEndAsync(current, person, ct))
            {
                await threads.PostAsync(thread, replies.NotYoursToEnd(), ct);
                return;
            }
            if (current is { CardMessageId: { } card, CardProposalId: { } proposal } && await links.TakeCardAsync(current, proposal, ct))
                await threads.ClearQuestionAsync(thread, card, ChatThreadCards.CardTitle, Ended, ct);
            if (await links.RemoveAsync(current, ct))
            {
                await threads.PostAsync(thread, replies.Ended(current.Project), ct);
                return;
            }
            if (current != link) break;
        }
        // Gone meanwhile (another replica ended it), or changed twice: say what the thread shows now.
        await threads.PostAsync(thread, await links.ForThreadAsync(link.Platform, link.ThreadId, ct) is null
            ? replies.NothingToEnd() : replies.EndNotDone(), ct);
    }

    /// <summary>"/spec end" where the thread shows nothing.</summary>
    public Task NothingToEndAsync(ChatThreadMessage message, CancellationToken ct) => threads.PostAsync(
        new ChatThread(message.Platform, message.ChannelId, message.ThreadId, message.UserId,
            threads.ReplyEndpointFor(message.Platform, message.ChannelId)), replies.NothingToEnd(), ct);

    // A closed conversation keeps nobody's thread: whoever is linked may free it.
    private async Task<bool> MayEndAsync(ChatThreadLink link, ClaimsPrincipal person, CancellationToken ct)
    {
        if (SpecDialogOwnership.PrincipalOf(person) == link.LinkedBy) return true;
        if (link.SessionId is not { } sessionId) return false;
        return await links.CurrentDialogAsync(sessionId, ct) is not { } dialog
            || (await ownership.MayWatchAsync(dialog, person, ct) && await writers.MayEnterAsync(person, dialog, ct));
    }
}
