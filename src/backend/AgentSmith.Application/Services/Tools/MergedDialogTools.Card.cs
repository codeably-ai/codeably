using System.ComponentModel;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using Microsoft.Extensions.AI;
using static AgentSmith.Application.Services.Tools.MergedTools;

namespace AgentSmith.Application.Services.Tools;

/// <summary>2026-11-18-9c1cd: what the dialog master states for the conversation's card — its name, its picture and its questions.</summary>
public static partial class MergedDialogTools
{
    /// <summary>state_work_picture with state_open_questions folded in; 2026-12-06-9801b: its questions told by surface.</summary>
    public static AIFunction StateWorkPicture(AIFunction? picture, AIFunction? questions, TurnSurface surface = TurnSurface.Person) =>
        AIFunctionFactory.Create(surface == TurnSurface.Agent
            ? async ([Description(WorkPictureToolHost.KindDescription)] string? kind = null,
                     [Description(TruthDescription)] string? truth = null,
                     [Description(SizeDescription)] string? size = null,
                     [Description(WorkPictureToolHost.EffortDescription)] string? effort = null,
                     [Description(AgentOpenQuestionsDescription)] OpenQuestion[]? open_questions = null,
                     CancellationToken ct = default) =>
                await StateAsync(picture, questions, kind, truth, size, effort, open_questions, ct)
            : async ([Description(WorkPictureToolHost.KindDescription)] string? kind = null,
                     [Description(TruthDescription)] string? truth = null,
                     [Description(SizeDescription)] string? size = null,
                     [Description(WorkPictureToolHost.EffortDescription)] string? effort = null,
                     [Description(PersonOpenQuestionsDescription)] OpenQuestion[]? open_questions = null,
                     CancellationToken ct = default) =>
                await StateAsync(picture, questions, kind, truth, size, effort, open_questions, ct),
            WorkPictureToolHost.Name,
            "Records this conversation's work picture — the kind of undertaking, where its truth lives, its size and the "
            + "effort its review may spend — and/or the open questions that ride the draft. Call it again to correct; the "
            + "last call replaces each. It is not a source read.");

    /// <summary>name_conversation, offered on every turn; a named conversation keeps its name.</summary>
    public static AIFunction NameConversation(AIFunction? name, TurnSurface surface = TurnSurface.Person) =>
        AIFunctionFactory.Create(
            async ([Description("One line of plain prose, no markup, at most 120 characters.")] string subject,
                   CancellationToken ct = default) =>
                await Call(name, "Not stored: this conversation already has a name, and it keeps it. Write your reply.", ct, ("subject", subject)),
            NameConversationToolHost.Name,
            surface == TurnSurface.Agent ? AgentNameDescription : PersonNameDescription);

    private static async Task<string> StateAsync(
        AIFunction? picture, AIFunction? questions, string? kind, string? truth, string? size, string? effort,
        OpenQuestion[]? open_questions, CancellationToken ct)
    {
        var states = !string.IsNullOrWhiteSpace(kind) || !string.IsNullOrWhiteSpace(truth) || !string.IsNullOrWhiteSpace(size);
        if (!states && open_questions is null)
            return "Error: pass the picture (kind, truth, size) or open_questions, or both.";
        var answers = new List<string>();
        if (states)
            answers.Add(Text(await Call(picture, "Error: this turn keeps no work picture.", ct,
                ("kind", kind ?? string.Empty), ("truth", truth ?? string.Empty), ("size", size ?? string.Empty), ("effort", effort))));
        if (open_questions is not null)
            answers.Add(Text(await Call(questions, "Error: this turn keeps no open questions.", ct, ("questions", open_questions))));
        return string.Join("\n", answers);
    }

    private static string Text(object? result) => result switch
    {
        null => string.Empty,
        string s => s,
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } e => e.GetString() ?? string.Empty,
        var other => other.ToString() ?? string.Empty,
    };
}
