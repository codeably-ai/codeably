using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.SpecDialog;

/// <summary>
/// 2026-12-07-77d3f: the PoC builder's prompt — the conversation so far, whether the PoC exists yet, which answers shape_poc
/// takes on this installation (company sign-in only on a target whose proxy signs people in), and what this turn opened.
/// 2026-12-10-0bcec: and the conversation's uploads, each with its path under /work/uploads. 2026-12-10-0bceb: on the
/// repair pass, the red check's output and what to do about it. 2026-12-14-666cd: and the PoC's variables by name and kind,
/// never a value, with request_variable as the way to ask for one. 2026-12-14-666cc: and the sketch the person accepted with
/// Build it like this — called a sketch, never a template: the template is the installation's starter app.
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
            {Variables(turn)}{Uploads(turn)}{PocBuildSketchSection.Render(turn)}{Repair(pipeline)}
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

    /// <summary>2026-12-14-666cd: the PoC's variables, which the app reads from process.env in the preview and the deployment
    /// alike — names and kinds only. A value never reaches this prompt or the build sandbox.</summary>
    internal static string Variables(PocBuildTurn? turn)
    {
        if (turn?.PocId is null) return string.Empty;
        var lines = turn.Variables.Select(v => $"- {v.Name} ({(v.Secret ? "secret" : "plain")})").ToList();
        var held = lines.Count == 0 ? "The PoC holds no variables yet." : string.Join("\n", lines);
        return $"""

            ## Variables
            The app reads these from process.env, in the preview as after publishing. Their values are not shown to you and are
            not in {PocBuildPaths.Root}. To need a new one (an API key, a token, a setting), call request_variable with its name;
            never ask for a value in the chat.
            {held}

            """;
    }

    /// <summary>2026-12-10-0bcec: what the person uploaded — named with its path, so the agent knows it with or without
    /// vision. Read with read_file; never copied into the PoC unless the person asks for it.</summary>
    internal static string Uploads(PocBuildTurn? turn)
    {
        if (turn is null || turn.Uploads.Count == 0) return string.Empty;
        var lines = turn.Uploads.Select(u => u.Failure is { } why
            ? $"- {u.Folder}/ ({(u.IsImage ? "image" : "files")}): could not be copied — {why}"
            : u.IsImage
                ? $"- {u.Folder}/{u.Files.FirstOrDefault()} (image the person attached; shown to you as an image when your model sees images)"
                : $"- {u.Folder}/ (files the person attached): {string.Join(", ", u.Files.Take(MaxFilesListed))}"
                  + (u.Files.Count > MaxFilesListed ? $" and {u.Files.Count - MaxFilesListed} more" : string.Empty));
        return $"""

            ## Uploads
            The person attached these; read them with read_file (absolute path). They are not part of the PoC: copy what the
            app needs into {PocBuildPaths.Root} yourself.
            {string.Join("\n", lines)}

            """;
    }

    /// <summary>2026-12-10-0bceb: the repair pass — the check that kept the turn's change out of the preview.</summary>
    internal static string Repair(PipelineContext pipeline)
    {
        if (!pipeline.TryGet<string>(ContextKeys.PocBuildCheckRed, out var red) || string.IsNullOrWhiteSpace(red)) return string.Empty;
        return $"""

            ## Fix the check
            Your change does not pass the check (npm run check: the type check of web and api), so nothing reached the
            preview. Fix these errors in {PocBuildPaths.Root} and run npm run check until it is green; change nothing else.
            Your earlier reply stands, so answer here in one short sentence.
            {red}

            """;
    }

    private const int MaxFilesListed = 20; // not a limit: how many of a set's paths the prompt names; read_file reads all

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
