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
/// and a message that waited for the turn that opened one goes to that conversation instead.
/// </summary>
internal sealed class FrontDeskTurnRunner(
    FrontDeskAdmission admission, FrontDeskThreads store, FrontDeskTurn turn, ChatThreadLinks links,
    IChatThreadWindow window, ChatThreadAdapters threads, TimeProvider clock, ILogger<FrontDeskTurnRunner> logger) : IChatFrontDesk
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
        var stored = await store.EarlierAsync(thread, ct);
        var earlier = stored.Where(l => l.With == message.UserId).ToList();
        var reply = await turn.AnswerAsync(new FrontDeskCaller(person, thread, Words(earlier, message.Text)),
            new FrontDeskExchange(earlier, message.Text));
        await threads.PostAsync(thread, reply.Defused(thread.Platform), ct); // 2026-12-07-8c7f: no broadcast or mention
        if (await IsLinkedAsync(thread, ct)) await hold.DropAsync(ct);
        else await hold.ReleaseAsync([.. stored, new(true, message.Text, message.UserId), new(false, reply, message.UserId)], admission.HistoryChars, ct);
    }

    private async Task<bool> IsLinkedAsync(ChatThread thread, CancellationToken ct) =>
        await links.ForThreadAsync(thread.Platform, thread.ThreadId!, ct) is not null;

    // What this person said at the desk, oldest first — the first message of a conversation the desk opens for them. Each
    // person in a thread has an exchange of their own, so nobody else's words reach their turn or their conversation.
    private static string Words(IEnumerable<FrontDeskLine> earlier, string message) =>
        string.Join("\n\n", earlier.Where(l => l.FromPerson).Select(l => l.Text).Append(message));
}
