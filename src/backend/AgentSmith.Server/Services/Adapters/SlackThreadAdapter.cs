using System.Text.Json.Nodes;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Slack's thread poster: every message is a reply under the thread's ts. A question is posted
/// with the same blocks a live typed question uses, so its buttons come back through the
/// interaction endpoint carrying the question id — nothing here waits for them.
/// 2026-12-06-d153b: a direct message is one thread keyed by its channel, so it is answered at the top level.
/// 2026-12-07-dce3b: a private reply opens the person's direct message (conversations.open, scope im:write), is sent
/// there, and only then points to it from the thread.
/// 2026-12-08-c513a: a running turn is an hourglass reaction on the person's message (scope reactions:write).
/// </summary>
public sealed class SlackThreadAdapter(
    SlackApiClient api,
    SlackTypedQuestionBlockBuilder questionBlocks,
    SlackMessageBlockBuilder messageBlocks,
    ILogger<SlackThreadAdapter> logger) : IChatThreadAdapter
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
        return new PostedMessage(ts);
    }

    public async Task ClearQuestionAsync(
        ChatThread thread, string messageId, string questionText, string outcome, CancellationToken cancellationToken)
    {
        var (text, blocks) = messageBlocks.BuildQuestionAnswered(questionText, outcome);
        await api.PostAsync("chat.update", new { channel = thread.ChannelId, ts = messageId, text, blocks }, cancellationToken);
    }

    public async Task<bool> PostPrivatelyAsync(
        ChatThread thread, ChatPrivateAddress to, string text, string pointer, CancellationToken cancellationToken)
    {
        try
        {
            var opened = await api.PostAsync("conversations.open", new { users = to.Account.ChatUserId }, cancellationToken);
            if (!IsOk(opened) || opened?["channel"]?["id"]?.GetValue<string>() is not { Length: > 0 } direct) return false;
            if (!IsOk(await api.PostAsync("chat.postMessage", new { channel = direct, text }, cancellationToken))) return false;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Private Slack reply to {User} failed", to.Account.ChatUserId);
            return false;
        }
        await PointAsync(thread, pointer, cancellationToken);
        return true;
    }

    internal const string BusyReaction = "hourglass_flowing_sand";

    public Task ShowBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken) =>
        ReactAsync("reactions.add", thread, messageId, cancellationToken);

    public Task ClearBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken) =>
        ReactAsync("reactions.remove", thread, messageId, cancellationToken);

    internal const string MissingScope = "Slack shows no hourglass on a message being answered: the app lacks the "
        + "reactions:write scope. Add it under OAuth & Permissions and reinstall the app.";
    private int _scopeTold; // the adapter is a singleton: once per process

    // An already-set or already-gone reaction is no news; a missing scope is told once per process, not per message.
    private async Task ReactAsync(string method, ChatThread thread, string? messageId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        var answer = await api.PostAsync(method, new { channel = thread.ChannelId, timestamp = messageId, name = BusyReaction },
            cancellationToken, logRefusal: false);
        if (answer?["error"]?.GetValue<string>() == "missing_scope" && Interlocked.Exchange(ref _scopeTold, 1) == 0)
            logger.LogWarning(MissingScope);
    }

    private async Task PointAsync(ChatThread thread, string pointer, CancellationToken cancellationToken)
    {
        try { await PostAsync(thread, pointer, cancellationToken); }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Pointer to a private Slack reply in {Channel} failed", thread.ChannelId);
        }
    }

    private static bool IsOk(JsonNode? response) => response?["ok"]?.GetValue<bool>() == true;
}
