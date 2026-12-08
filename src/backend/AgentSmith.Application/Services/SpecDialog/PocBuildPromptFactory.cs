using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.SpecDialog;

/// <summary>
/// 2026-12-07-77d3f: the PoC builder's prompt — the conversation so far, whether the PoC exists yet, which answers shape_poc
/// takes on this installation (company sign-in only on a target whose proxy signs people in), and what this turn opened.
/// </summary>
public sealed class PocBuildPromptFactory(PocsConfigSource config)
{
    public string Build(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var turn = pipeline.TryGet<PocBuildTurn>(ContextKeys.PocBuildTurn, out var t) ? t : null;
        return $"""
            ## PoC conversation
            The conversation so far, oldest first. Respond to the LAST user turn.

            {DialogTranscriptSection.Render(pipeline, DialogTranscriptSection.Of(pipeline), stewarded: true)}

            ## This PoC
            {State(turn)}
            {Targets()}

            ## Your reply
            Write the reply text now — it is delivered verbatim to the conversation. Keep it short: what you built or changed,
            and what the person sees in the preview. What changed in {PocBuildPaths.Root} is pushed when the turn ends.
            """;
    }

    private static string State(PocBuildTurn? turn) => turn switch
    {
        null => "No build turn was seeded.",
        { Refusal: { } why } => $"The build sandbox could not be opened: {why}",
        { PocId: null } => "There is no PoC yet. Ask the first questions in one ask_human batch, then call shape_poc with the answers.",
        _ => $"The PoC exists and its files are in {PocBuildPaths.Root}. A small change needs no questions.",
    };

    private string Targets()
    {
        var targets = config.Current().Targets;
        var signIn = targets.Where(t => t.SignInProxy).Select(t => t.Name).ToList();
        var names = string.Join(", ", targets.Select(t => t.Name));
        return signIn.Count == 0
            ? $"Targets: {names}. No target has a proxy that signs people in, so PoCs here run without sign-in: ask nothing about it and pass sign_in '{PocShapeChoices.NoSignIn}'."
            : $"Targets: {names}. Company sign-in can be offered on: {string.Join(", ", signIn)}.";
    }
}
