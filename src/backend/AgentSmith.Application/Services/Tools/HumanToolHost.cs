using System.ComponentModel;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// Human-escalation host: exposes ask_human in every phase when a dialogue
/// transport + jobId are configured. Choices is a flat array of {label,
/// description?} entries; recommendation is carried by a separate top-level
/// recommended_index so the per-choice schema stays two-field flat for
/// OpenAI strict mode and small Ollama tool calling.
/// </summary>
public sealed class HumanToolHost : IToolHost
{
    private readonly IDialogueTransport? _dialogueTransport;
    private readonly string? _jobId;
    private readonly int _batchMax;

    public HumanToolHost(IDialogueTransport? dialogueTransport = null, string? jobId = null,
        int? questionBatchMax = null)
    {
        _dialogueTransport = dialogueTransport;
        _jobId = jobId;
        _batchMax = questionBatchMax ?? new Contracts.Models.Configuration.DialogueGlobalConfig().QuestionBatchMax;
    }

    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? phase, string? investigatorMode)
    {
        _ = phase;
        _ = investigatorMode;
        return [AIFunctionFactory.Create(AskHuman, name: "ask_human")];
    }

    [Description("Asks the human operator for guidance via the dialogue transport. choices is an optional flat list of [{label, description?}]; recommended_index points to a preferred choice when set. To ask several things at once, put them in questions; they are shown together and answered in one reply, in order.")]
    public async Task<string> AskHuman(
        [Description("Question text to display to the human. With questions set, the line shown above them.")] string question,
        [Description("Optional context block shown alongside the question.")] string? context = null,
        [Description("Optional list of choices. Each entry is {label, description?}.")] IReadOnlyList<AskHumanChoice>? choices = null,
        [Description("Optional 0-based index into choices identifying the recommended option.")] int? recommended_index = null,
        [Description("Optional. Who can answer: 'target' (the default) — what the code being changed should do; 'plan' — the plan across tickets; 'environment' — the environment the run works in, reported to the admin.")] string? answerer = null,
        [Description("Optional. Several questions asked together, each {question, choices?, recommended_index?}; the answers come back in one reply, in order.")] IReadOnlyList<AskHumanQuestion>? questions = null,
        CancellationToken ct = default)
    {
        // 2026-11-23-31dch: optional here; a value that names no answerer is refused with the values it may name.
        var who = answerer is null ? QuestionAnswerers.Target : QuestionAnswerers.Parse(answerer);
        if (who is null) return QuestionAnswerers.Refusal(answerer);
        if (AskHumanBatch.Refusal(questions, _batchMax) is { } tooMany) return tooMany;
        if (_dialogueTransport is null || _jobId is null)
            return "Error: Dialogue transport not configured.";
        var dq = Question(question, context, AskHumanBatch.Choices(choices), recommended_index, AskHumanBatch.Of(questions)) with
        {
            Answerers = [who],
        };
        await _dialogueTransport.PublishQuestionAsync(_jobId, dq, ct);
        var answer = await _dialogueTransport.WaitForAnswerAsync(_jobId, dq.QuestionId, TimeSpan.FromMinutes(5), ct);
        return answer is null ? "Answer (timeout): " : $"Answer: {answer.Answer}";
    }

    private static DialogQuestion Question(string text, string? context, IReadOnlyList<DialogChoice>? choices,
        int? recommended, IReadOnlyList<DialogBatchQuestion>? batch) =>
        new(Guid.NewGuid().ToString("N"), choices is not null || batch is not null ? QuestionType.Choice : QuestionType.FreeText,
            text, context, choices, "", TimeSpan.FromMinutes(5), recommended)
        {
            Batch = batch,
        };

    /// <summary>LLM-facing choice shape: two primitive fields, nothing nested.</summary>
    public sealed record AskHumanChoice(
        [property: Description("Short choice label (what the user sees and selects).")] string label,
        [property: Description("Optional explanation of what this choice means or its implications.")] string? description = null);
}
