using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Events;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.ChatRuns;

/// <summary>
/// Posts the question a bound run is asking to its thread, once. The question is read where the
/// run left it: the parked checkpoint (durable — it outlives the hot stream and every restart),
/// else the run's live dialogue stream. A question already answered, or already posted, is not
/// posted again; recording it on the binding is conditional, so one replica posts it.
/// 2026-12-06-d153e: a question first posted as information — live, before its checkpoint was written — is posted once
/// more with its buttons when the checkpoint appears.
/// </summary>
public sealed class ChatRunQuestionRelay(
    IRunCheckpointStore checkpoints,
    IDialogueQuestionReader liveQuestions,
    IDialogueAnswerInbox inbox,
    IChatRunBindingStore bindings,
    ChatRunQuestionPost post,
    ILogger<ChatRunQuestionRelay> logger)
{
    public async Task<bool> RelayAsync(ChatRunBindingFact binding, CancellationToken ct)
    {
        var (question, parked) = await PendingAsync(binding.RunId, ct);
        if (question is null || (question.QuestionId == binding.QuestionId && binding.QuestionJson is not null)) return false;
        var answerable = await post.IsAnswerableAsync(question, parked, ct);
        if (question.QuestionId == binding.QuestionId && !answerable) return false;
        if (await inbox.GetAsync(binding.RunId, question.QuestionId, ct) is not null) return false;
        if (!await bindings.TryRecordQuestionAsync(
                binding.RunId, question.QuestionId, answerable ? JsonSerializer.Serialize(question) : null, ct))
            return false;

        await post.PostAsync(ChatThread.Of(binding), binding.RunId, question, answerable, ct);
        logger.LogInformation("Question '{QuestionId}' of run {RunId} posted to its chat thread{Buttons}",
            question.QuestionId, binding.RunId, answerable ? " with buttons" : string.Empty);
        return true;
    }

    private async Task<(DialogQuestion? Question, RunCheckpointRecord? Parked)> PendingAsync(string runId, CancellationToken ct)
    {
        var checkpoint = await checkpoints.GetByRunIdAsync(runId, ct);
        if (PendingQuestionInfo.FromCheckpoint(checkpoint, logger) is not null)
            return (JsonSerializer.Deserialize<DialogQuestion>(checkpoint!.QuestionJson), checkpoint);
        return (await liveQuestions.LatestAsync(runId, ct), null);
    }
}
