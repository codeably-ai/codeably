using System.ComponentModel;
using AgentSmith.Application.Services.Pocs.Variables;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Application.Models;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-14-666cd: request_variable on the PoC builder's surface — asks the person to store one of the PoC's variables or
/// secrets by name. The question carries the name (DialogQuestion.PocVariable); its card stores the value in the PoC's
/// store and the answer is only the fixed text that it is set, so no value reaches the transcript, the model or the build
/// sandbox. Published and awaited as ask_human is; refused before a PoC exists and for a name the variables rule refuses.
/// </summary>
public sealed class RequestVariableToolHost(PocBuildTurn turn, PocVariableRules rules, IDialogueTransport? transport, string? jobId)
    : IToolHost
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(5); // not a limit: ask_human's own wait

    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? stage, string? investigatorMode) =>
        [AIFunctionFactory.Create(RequestVariable, name: "request_variable")];

    [Description("Asks the person to store a variable or secret of this PoC by name (an API key, a token, a setting the app reads "
        + "from process.env). Never ask for such a value in the chat: the person stores it on a card, the preview restarts with it, "
        + "and you get back only that it is set, never the value.")]
    public async Task<string> RequestVariable(
        [Description("The environment variable name, upper case, e.g. MAPS_API_KEY.")] string name,
        [Description("True for a secret (a key, a password, a token); false for a plain setting.")] bool secret,
        [Description("One sentence for the person: what the app needs it for.")] string why,
        CancellationToken ct = default)
    {
        if (turn.PocId is null) return "Error: there is no PoC yet; shape it first, then ask for its variables.";
        if (rules.NameProblem(name) is { } problem) return $"Error: {problem}";
        if (transport is null || jobId is null) return "Error: Dialogue transport not configured.";
        var question = new DialogQuestion(Guid.NewGuid().ToString("N"), QuestionType.FreeText, why, null, null, "", Wait)
        {
            PocVariable = new DialogPocVariable(name, secret),
        };
        await transport.PublishQuestionAsync(jobId, question, ct);
        var answer = await transport.WaitForAnswerAsync(jobId, question.QuestionId, Wait, ct);
        return answer is null ? "Answer (timeout): " : $"Answer: {answer.Answer}";
    }
}
