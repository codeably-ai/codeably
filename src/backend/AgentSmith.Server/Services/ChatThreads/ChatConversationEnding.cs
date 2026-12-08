using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-8126b: ends what a chat thread shows. The link goes — a direct message, one thread for good, is free for a
/// new /spec — and the conversation itself stays open on the dashboard, where it can be continued or deleted. Ended by
/// the person who linked the thread, or by anyone who may write into the conversation.
/// </summary>
internal sealed class ChatConversationEnding(
    ChatThreadPerson persons, ChatThreadLinks links, ChatThreadAdapters threads, ChatThreadReplies replies,
    SpecDialogOwnership ownership)
{
    internal const string Ended = "Ended in chat";

    public async Task EndAsync(ChatThreadLink link, ChatThreadMessage message, CancellationToken ct)
    {
        var thread = ChatThreadMirror.ThreadOf(link);
        if (await persons.ResolveAsync(thread, message.Account, message.IsDirectMessage, ct) is not { } person) return;
        if (!await MayEndAsync(link, person, ct))
        {
            await threads.PostAsync(thread, replies.NotYoursToEnd(), ct);
            return;
        }
        if (link is { CardMessageId: { } card, CardProposalId: { } proposal } && await links.TakeCardAsync(link, proposal, ct))
            await threads.ClearQuestionAsync(thread, card, ChatThreadCards.CardTitle, Ended, ct);
        await links.RemoveAsync(link, ct);
        await threads.PostAsync(thread, replies.Ended(link.Project), ct);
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
        return await links.CurrentDialogAsync(sessionId, ct) is not { } dialog || await ownership.MayWatchAsync(dialog, person, ct);
    }
}
