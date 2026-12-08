using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Extensions.Logging;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Handles Teams Adaptive Card Action.Submit callbacks.
/// Routes question answers to the TeamsAdapter (pending typed questions), a linked conversation's card, or —
/// 2026-12-06-d153e — the run a run question's card names, answered as the linked person who submitted it.
/// </summary>
public sealed class TeamsInteractionHandler(
    TeamsAdapter adapter,
    ILogger<TeamsInteractionHandler> logger,
    Contracts.IChatThreadWindow? window = null, // 2026-12-06-d153b: a submit on a linked thread's card, as the clicker
    Contracts.IChatRunQuestionClicks? runQuestions = null)
{
    public async Task HandleAsync(
        string conversationId,
        string userId,
        JsonNode activityValue,
        CancellationToken cancellationToken)
    {
        try
        {
            var questionId = activityValue["questionId"]?.GetValue<string>();
            var answer = activityValue["answer"]?.GetValue<string>();

            if (string.IsNullOrWhiteSpace(questionId) || string.IsNullOrWhiteSpace(answer))
            {
                logger.LogWarning("Teams interaction missing questionId or answer");
                return;
            }

            // Handle freetext: the actual answer is in the "freetext" input field
            if (answer == "__freetext__")
            {
                answer = activityValue["freetext"]?.GetValue<string>() ?? "";
            }

            // Handle approval comment
            var comment = activityValue["comment"]?.GetValue<string>();

            await HandleJobQuestionAsync(conversationId, userId, questionId, answer, comment, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling Teams interaction for conversation {ConversationId}", conversationId);
        }
    }

    private async Task HandleJobQuestionAsync(
        string conversationId, string userId, string questionId,
        string answer, string? comment, CancellationToken ct)
    {
        // A typed question this replica asked completes its own wait; a run question's card answers its run.
        var dialogAnswer = new DialogAnswer(questionId, answer, comment, DateTimeOffset.UtcNow, userId);
        var click = new ChatThreadClick(DispatcherDefaults.PlatformTeams, conversationId, conversationId, userId, questionId, answer);
        var typed = adapter.TryCompleteTypedQuestion(questionId, dialogAnswer);
        if (!typed && window is not null && await window.TryClickAsync(click, ct))
            return; // 2026-12-06-d153b: a linked thread's card answers its proposal through Work it out
        if (typed || (runQuestions is not null && await runQuestions.ClickAsync(click, comment, ct) == ChatRunClickOutcome.Answered))
        {
            logger.LogInformation("Teams question '{QuestionId}' answered with '{Answer}' by {User}", questionId, answer, userId);
            return;
        }
        logger.LogInformation("Teams answer for {QuestionId} in {ConversationId} answered nothing", questionId, conversationId);
    }
}
