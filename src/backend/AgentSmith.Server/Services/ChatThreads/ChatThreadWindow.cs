using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: the chat side of a thread window. A /spec is the opener's; a message in a thread that shows a
/// conversation is the inbound's; a click on the card the thread shows answers that proposal. Anything else is left
/// to the caller, as before. 2026-12-08-8126b: "end", "beenden" or "/spec end" ends what the thread shows.
/// </summary>
internal sealed class ChatThreadWindow(
    SpecCommandParser parser, ChatConversationOpener opener, ChatThreadInbound inbound, ChatThreadLinks links,
    ChatConversationEnding ending)
    : IChatThreadWindow
{
    public async Task<bool> TryMessageAsync(ChatThreadMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (string.IsNullOrEmpty(message.ThreadId)) return false;
        if (ChatEndWords.Of(message.Text) is var end and not ChatEndWord.None) return await EndAsync(message, end, ct);
        if (parser.Parse(message.Text) is SpecOpenCommand open)
        {
            await opener.OpenAsync(message, open, ct);
            return true;
        }
        if (await links.ForThreadAsync(message.Platform, message.ThreadId, ct) is not { } link) return false;
        await inbound.MessageAsync(link, message, ct);
        return true;
    }

    // 2026-12-08-8126b: a bare word where nothing is shown is left to the caller (the front desk reads it); the command is answered.
    private async Task<bool> EndAsync(ChatThreadMessage message, ChatEndWord end, CancellationToken ct)
    {
        if (await links.ForThreadAsync(message.Platform, message.ThreadId!, ct) is { } link)
        {
            // A question waiting in the conversation takes a bare word as its answer; "/spec end" still ends.
            if (end == ChatEndWord.Word && ending.WaitsOnAnswer(link)) await inbound.MessageAsync(link, message, ct);
            else await ending.EndAsync(link, message, ct);
        }
        else if (end == ChatEndWord.Command)
            await ending.NothingToEndAsync(message, ct);
        else
            return false;
        return true;
    }

    // A card posted at the top of a direct message carries no thread; the direct message is keyed by its channel.
    public async Task<bool> TryClickAsync(ChatThreadClick click, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(click);
        var link = await links.ForThreadAsync(click.Platform, click.ThreadId ?? click.ChannelId, ct);
        if (link is null || link.CardProposalId != click.QuestionId) return false;
        await inbound.ClickAsync(link, click, ct);
        return true;
    }
}
