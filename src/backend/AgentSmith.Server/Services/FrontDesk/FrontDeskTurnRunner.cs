using AgentSmith.Contracts.Models;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatThreads;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: the chat front desk. A message outside a linked thread is admitted, the thread is held (a message
/// during a turn waits for it), the turn runs on the installation with the thread's earlier exchange, and its reply is
/// posted to the thread. Each writer's exchange is kept for their next message, or dropped once the thread shows a conversation —
/// and a message that waited for the turn that opened one goes to that conversation instead. 2026-12-07-dce3b: outside a
/// direct message the reply goes to the asker privately, the thread gets a pointer — or, when that fails, a line asking
/// for a direct message, which is then the desk's line of the exchange; the answer is never posted to the channel.
/// 2026-12-08-c513a: the message shows a busy sign while the turn runs; a turn that opened a conversation leaves it for
/// the conversation's first reply to take.
/// </summary>
internal sealed class FrontDeskTurnRunner(
    FrontDeskAdmission admission, FrontDeskThreads store, FrontDeskTurn turn, ChatThreadLinks links,
    IChatThreadWindow window, ChatThreadAdapters threads, TimeProvider clock, ILogger<FrontDeskTurnRunner> logger,
    ChatBusy? busy = null) : IChatFrontDesk
{
    public async Task TakeAsync(ChatThreadMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        var thread = new ChatThread(message.Platform, message.ChannelId, message.ThreadId ?? message.ChannelId, message.UserId,
            threads.ReplyEndpointFor(message.Platform, message.ChannelId));
        if (await admission.AdmitAsync(thread, message, ct) is not { } person) return;
        await using var hold = await FrontDeskHold.TakeAsync(store, thread, clock, logger, ct);
        if (await IsLinkedAsync(thread, ct))
        {
            await hold.DropAsync(ct);
            await window.TryMessageAsync(message with { ThreadId = thread.ThreadId }, ct);
            return;
        }
        if (busy is not null) await busy.MarkAsync(thread, message.MessageId, ct);
        var stored = await store.EarlierAsync(thread, ct);
        var earlier = stored.Where(l => l.With == message.UserId).ToList();
        var reply = await turn.AnswerAsync(new FrontDeskCaller(person, thread, Words(earlier, message.Text), message.IsDirectMessage),
            new FrontDeskExchange(earlier, message.Text));
        var said = await AnswerAsync(thread, message, reply, ct);
        if (await IsLinkedAsync(thread, ct)) await hold.DropAsync(ct);
        else
        {
            if (busy is not null) await busy.ClearAsync(thread, ct);
            await hold.ReleaseAsync([.. stored, new(true, message.Text, message.UserId), new(false, said, message.UserId)], admission.HistoryChars, ct);
        }
    }

    internal const string NotPrivately = "I could not answer you privately here. Send me a direct message and ask there.";

    // What the desk said to the person: the reply, or the line saying it could not be delivered privately.
    private async Task<string> AnswerAsync(ChatThread thread, ChatThreadMessage message, string reply, CancellationToken ct)
    {
        // 2026-12-07-8c7f: no broadcast or mention; 2026-12-08-c513b: converted for Slack first, so that holds for the result
        var defused = reply.Rendered(thread.Platform).Defused(thread.Platform);
        if (message.IsDirectMessage) await threads.PostAsync(thread, defused, ct);
        else if (!await threads.PostPrivatelyAsync(thread, message.Writer, defused,
                     message.Writer.Pointer("I replied to you in our direct chat."), ct))
        {
            await threads.PostAsync(thread, NotPrivately, ct);
            return NotPrivately;
        }
        return reply;
    }

    private async Task<bool> IsLinkedAsync(ChatThread thread, CancellationToken ct) =>
        await links.ForThreadAsync(thread.Platform, thread.ThreadId!, ct) is not null;

    // What this person said at the desk, oldest first — the first message of a conversation the desk opens for them. Each
    // person in a thread has an exchange of their own, so nobody else's words reach their turn or their conversation.
    private static string Words(IEnumerable<FrontDeskLine> earlier, string message) =>
        string.Join("\n\n", earlier.Where(l => l.FromPerson).Select(l => l.Text).Append(message));
}
