using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Extensions.Logging;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Handles Slack interactive component callbacks (button clicks). 2026-12-06-d153d: the clarification
/// buttons are gone with the intent engine that posted them. 2026-12-06-d153e: a run question's button answers the run
/// it names, as the linked person who clicked.
/// </summary>
public sealed class SlackInteractionHandler(
    SlackAdapter adapter,
    ILogger<SlackInteractionHandler> logger,
    Contracts.IChatThreadWindow? window = null, // 2026-12-06-d153b: a click on a linked thread's card, as the clicker
    Contracts.IChatRunQuestionClicks? runQuestions = null)
{
    public async Task HandleAsync(
        string channelId,
        string questionId,
        string answer,
        JsonNode payload,
        CancellationToken cancellationToken)
    {
        try
        {
            await HandleJobQuestionAsync(channelId, questionId, answer, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling interaction for channel {ChannelId}", channelId);
        }
    }

    private async Task HandleJobQuestionAsync(
        string channelId, string questionId, string answer, JsonNode payload, CancellationToken ct)
    {
        // A typed question this replica asked completes its own wait; a linked thread's card answers its proposal
        // through Work it out (2026-12-06-d153b); a run question's button answers its run (2026-12-06-d153e).
        // 2026-12-06-d153a: the id alone — a username is no account key, and a chat link is keyed by the id.
        var userId = payload["user"]?["id"]?.GetValue<string>() ?? "unknown";
        var dialogAnswer = new DialogAnswer(questionId, answer, Comment: null, DateTimeOffset.UtcNow, userId);
        var thread = ThreadOf(payload);
        var slack = DispatcherDefaults.PlatformSlack;
        var typed = adapter.TryCompleteTypedQuestion(questionId, dialogAnswer);
        var click = new ChatThreadClick(slack, channelId, thread, userId, questionId, answer);
        // The linked thread's decision clears its card itself.
        if (!typed && window is not null && await window.TryClickAsync(click, ct)) return;
        if (!typed && await RunQuestionAsync(click, ct) != ChatRunClickOutcome.Answered)
        {
            logger.LogInformation("Click on {QuestionId} in {ChannelId} answered nothing", questionId, channelId);
            return;
        }
        await UpdateQuestionMessageAsync(channelId, questionId, answer, payload, ct);
        logger.LogInformation("Question '{QuestionId}' clicked '{Answer}' by {User}", questionId, answer, userId);
    }

    private async Task<ChatRunClickOutcome> RunQuestionAsync(ChatThreadClick click, CancellationToken ct) =>
        runQuestions is null ? ChatRunClickOutcome.NotRunQuestion : await runQuestions.ClickAsync(click, null, ct);

    // A question posted inside a thread carries the thread's ts; one posted at the top has none.
    private static string? ThreadOf(JsonNode payload) =>
        payload["message"]?["thread_ts"]?.GetValue<string>()
        ?? payload["container"]?["thread_ts"]?.GetValue<string>();

    private async Task UpdateQuestionMessageAsync(
        string channelId, string questionId, string answer, JsonNode payload, CancellationToken ct)
    {
        var messageTs = payload["message"]?["ts"]?.GetValue<string>() ?? string.Empty;
        var questionText = payload["actions"]?[0]?["block_id"]?.GetValue<string>() ?? questionId;
        if (string.IsNullOrWhiteSpace(messageTs)) return;

        await adapter.UpdateQuestionAnsweredAsync(channelId, messageTs, questionText, answer, ct);
    }
}
