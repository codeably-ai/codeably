using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Slack's thread poster: every message is a reply under the thread's ts. A question is posted
/// with the same blocks a live typed question uses, so its buttons come back through the
/// interaction endpoint carrying the question id — nothing here waits for them.
/// 2026-12-06-d153b: a direct message is one thread keyed by its channel, so it is answered at the top level.
/// </summary>
public sealed class SlackThreadAdapter(
    SlackApiClient api,
    SlackTypedQuestionBlockBuilder questionBlocks,
    SlackMessageBlockBuilder messageBlocks) : IChatThreadAdapter
{
    public string Platform => DispatcherDefaults.PlatformSlack;

    public string? ReplyEndpointFor(string channelId) => null;

    public Task PostAsync(ChatThread thread, string text, CancellationToken cancellationToken) =>
        api.PostAsync("chat.postMessage",
            new { channel = thread.ChannelId, text, thread_ts = SlackTimestamp.ThreadOf(thread.ChannelId, thread.ThreadId) },
            cancellationToken);

    public async Task<PostedMessage> PostQuestionAsync(ChatThread thread, DialogQuestion question, CancellationToken cancellationToken)
    {
        var ts = SlackApiClient.ExtractTimestamp(await api.PostAsync("chat.postMessage", new
        {
            channel = thread.ChannelId,
            text = $":thought_balloon: *Question:* {question.Text}",
            blocks = questionBlocks.Build(question),
            thread_ts = SlackTimestamp.ThreadOf(thread.ChannelId, thread.ThreadId),
        }, cancellationToken));
        return new PostedMessage(ts, SlackTimestamp.ToTime(ts)); // 2026-11-11-205fh: Slack's own clock
    }

    public async Task ClearQuestionAsync(
        ChatThread thread, string messageId, string questionText, string outcome, CancellationToken cancellationToken)
    {
        var (text, blocks) = messageBlocks.BuildQuestionAnswered(questionText, outcome);
        await api.PostAsync("chat.update", new { channel = thread.ChannelId, ts = messageId, text, blocks }, cancellationToken);
    }
}
