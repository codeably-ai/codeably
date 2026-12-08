using System.ComponentModel;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-07-77d3f: shape_poc — the PoC this conversation builds, from the answers to the first questions. The first
/// shape creates it in state drafting (the import's checks: title, address free, the per-person limit), seeds its branch
/// from the template and wakes its preview; a later one changes its data and sign-in only.
/// </summary>
internal sealed class ShapePocToolHost(PocBuildTurn turn, IPocShaper shaper, PocBuildSeed seed) : IToolHost
{
    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? stage, string? investigatorMode)
    {
        _ = stage;
        _ = investigatorMode;
        return [AIFunctionFactory.Create(ShapePoc, name: "shape_poc")];
    }

    [Description("Creates the PoC this conversation builds, from the person's answers, and seeds it with the template app; "
        + "its preview starts. Called again, it changes where the PoC keeps its data and whether people sign in; title, address and look stay.")]
    public async Task<string> ShapePoc(
        [Description("The PoC's title, as people see it.")] string title,
        [Description("The address: lowercase letters, digits and dashes; it becomes part of the PoC's URL.")] string address,
        [Description("'database' for a database, 'browser' for the browser's own storage.")] string data,
        [Description("'company' for the company sign-in, 'none' for no sign-in.")] string sign_in,
        [Description("'installation' for this installation's design, 'plain' for the template's neutral one.")] string look,
        [Description("Optional: the target, when several are configured.")] string? target = null,
        CancellationToken ct = default)
    {
        if (PocShapeChoices.DatabaseKindOf(data) is not { } kind) return $"Error: data takes '{PocShapeChoices.Database}' or '{PocShapeChoices.Browser}', not '{data}'.";
        if (SignInOf(sign_in) is not { } signIn) return $"Error: sign_in takes '{PocShapeChoices.CompanySignIn}' or '{PocShapeChoices.NoSignIn}', not '{sign_in}'.";
        if (LookOf(look) is not { } chosenLook) return $"Error: look takes '{PocShapeChoices.InstallationLook}' or '{PocShapeChoices.PlainLook}', not '{look}'.";
        var answer = await shaper.ShapeAsync(new PocShapeOrder(turn.ConversationId, title ?? string.Empty, address ?? string.Empty, kind, signIn, chosenLook, target), ct);
        if (answer.PocId is not { } pocId) return $"Error: {answer.Said}";
        turn.PocId = pocId;
        return answer.Created ? $"{answer.Said} {await seed.SeedAsync(turn, pocId, chosenLook, ct)}" : answer.Said;
    }

    private static bool? SignInOf(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        PocShapeChoices.CompanySignIn => true,
        PocShapeChoices.NoSignIn => false,
        _ => null,
    };

    private static string? LookOf(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        PocShapeChoices.InstallationLook => PocShapeChoices.InstallationLook,
        PocShapeChoices.PlainLook => PocShapeChoices.PlainLook,
        _ => null,
    };
}
