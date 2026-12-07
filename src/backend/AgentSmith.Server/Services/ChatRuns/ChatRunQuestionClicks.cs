using AgentSmith.Contracts.Services;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatThreads;

namespace AgentSmith.Server.Services.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: answers the run question a button names, as the clicker's linked person, through
/// <c>answer kind=run_question</c>. A question the run no longer waits on is not answered: a late click is checked
/// against the run's checkpoint first, for the friendlier reply, and the call names the button's question
/// (2026-12-07-dce3a), so a run that parks on a new question between that check and the call refuses it.
/// </summary>
internal sealed class ChatRunQuestionClicks(
    IChatToolCalls tools, ChatThreadPerson persons, IRunCheckpointStore checkpoints, ChatThreadAdapters threads,
    ChatThreadReplies replies) : IChatRunQuestionClicks
{
    public async Task<ChatRunClickOutcome> ClickAsync(ChatThreadClick click, string? comment, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(click);
        if (ChatRunQuestionKey.Parse(click.QuestionId) is not { } key) return ChatRunClickOutcome.NotRunQuestion;
        var thread = new ChatThread(click.Platform, click.ChannelId, click.ThreadId, click.UserId,
            threads.ReplyEndpointFor(click.Platform, click.ChannelId));
        if (!tools.IsAvailable) return await DeclineAsync(thread, replies.ApiOff(), ct);
        if (await persons.ResolveAsync(thread, click.Account, offered: false, ct) is not { } person)
            return ChatRunClickOutcome.Declined;
        if ((await checkpoints.GetByRunIdAsync(key.RunId, ct))?.QuestionId != key.QuestionId)
            return await DeclineAsync(thread, replies.RunQuestionGone(key.RunId), ct);
        var answer = await tools.CallAsync(person, "answer", new Dictionary<string, string?>
        {
            ["kind"] = "run_question", ["run_id"] = key.RunId, ["text"] = click.Answer, ["comment"] = comment,
            ["question_id"] = key.QuestionId,
        }, ct);
        return answer.Outcome == ChatToolOutcome.Done
            ? ChatRunClickOutcome.Answered
            : await DeclineAsync(thread, replies.Refused(answer.Detail), ct);
    }

    private async Task<ChatRunClickOutcome> DeclineAsync(ChatThread thread, string reply, CancellationToken ct)
    {
        await threads.PostAsync(thread, reply, ct);
        return ChatRunClickOutcome.Declined;
    }
}
