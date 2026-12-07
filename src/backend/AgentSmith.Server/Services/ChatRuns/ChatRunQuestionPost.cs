using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.Series;

namespace AgentSmith.Server.Services.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: how a bound run's question appears in its thread. It gets buttons only when a click can answer it:
/// the run is parked (the answer route needs its checkpoint), no series leads it, no secret is asked, and it is a
/// choice (by label), a confirmation or an approval. Each button carries the run and the question. Anything else is
/// information with the run's dashboard link.
/// </summary>
public sealed class ChatRunQuestionPost(ChatThreadAdapters adapters, ChatRunLink runLink, SeriesLedRun led)
{
    public async Task<bool> IsAnswerableAsync(DialogQuestion question, RunCheckpointRecord? parked, CancellationToken ct) =>
        parked is not null && question.SecretName is null
        && question.Type is QuestionType.Choice or QuestionType.Confirmation or QuestionType.Approval
        && await led.LeaderAsync(parked.Project, parked.TicketId, ct) is null;

    public Task PostAsync(ChatThread thread, string runId, DialogQuestion question, bool answerable, CancellationToken ct)
    {
        var link = runLink.For(runId);
        return answerable
            ? adapters.PostQuestionAsync(thread, Card(runId, question, link, thread.Platform), ct)
            : adapters.PostAsync(thread, Notice(runId, question, link).Defused(thread.Platform), ct);
    }

    // An approval answers approve or reject here; the offered shapes belong to a proposal, not to a run.
    private static DialogQuestion Card(string runId, DialogQuestion question, string? link, string platform) => question with
    {
        QuestionId = new ChatRunQuestionKey(runId, question.QuestionId).Value,
        Text = $"Run `{runId}` asks: {question.Text}".Defused(platform),
        Context = Context(question.Context?.Defused(platform), link),
        Choices = question.Type == QuestionType.Approval ? null : question.Choices,
    };

    // A plain address: Slack and Teams both link it, where either platform's link markup shows raw on the other.
    private static string? Context(string? context, string? link) => link is null
        ? context
        : string.IsNullOrWhiteSpace(context) ? $"Open it in codeably: {link}" : $"{context}\nOpen it in codeably: {link}";

    private static string Notice(string runId, DialogQuestion question, string? link)
    {
        var info = question.Type == QuestionType.Info;
        var body = info ? $":information_source: Run `{runId}`: {question.Text}" : $":question: Run `{runId}` asks: {question.Text}";
        if (link is null) return body;
        return $"{body}\n{(info ? "Details" : "Answer it in codeably")}: {link}";
    }
}
