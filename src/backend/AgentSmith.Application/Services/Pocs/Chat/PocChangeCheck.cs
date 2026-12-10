using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>What the check before a push found: green pushes, red pushes nothing, unchecked pushes and says why.</summary>
public enum PocChangeCheckOutcome { Green, Red, Unchecked }

/// <summary>The check's outcome and, for red, the start of its output; for unchecked, why it did not run.</summary>
public sealed record PocChangeCheckResult(PocChangeCheckOutcome Outcome, string Said);

/// <summary>
/// 2026-12-10-0bceb: the type check a PoC change passes before it is pushed into the preview — the template's
/// <c>npm run check</c> in /work/poc of the build sandbox, on the dev image's packages (/opt/poc-app/node_modules, linked
/// in when /work/poc has none). It does not run for a PoC whose template has no check script (before 1.2.0) or whose
/// package files differ from the dev image's, whose packages may then not match: that change pushes unchecked. A check
/// that runs past pocs.preview.check_timeout_seconds is red.
/// </summary>
public sealed class PocChangeCheck(PocsConfigSource config)
{
    public const string Template = "/opt/poc-app";
    private const int NoScript = 3, PackagesDiffer = 4, NoTemplate = 5; // not a limit: the check script's exit codes
    private const int OutputLines = 40; // not a limit: how much of a red check's output the agent and the log are shown

    private const string LinkLine =
        $"[ -e {PocBuildPaths.Root}/node_modules ] || [ -L {PocBuildPaths.Root}/node_modules ] || ln -s {Template}/node_modules {PocBuildPaths.Root}/node_modules";

    private const string LinkScript = $"[ -d {Template}/node_modules ] || exit 0\n{LinkLine}";

    private static readonly string CheckScript = $$"""
        cd {{PocBuildPaths.Root}} || exit {{NoTemplate}}
        [ -d {{Template}}/node_modules ] || exit {{NoTemplate}}
        node -e 'process.exit(require("./package.json").scripts?.check ? 0 : 3)' 2>/dev/null || exit {{NoScript}}
        for f in package.json package-lock.json web/package.json api/package.json; do
          cmp -s "$f" "{{Template}}/$f" || exit {{PackagesDiffer}}
        done
        {{LinkLine}}
        npm run --silent check 2>&1
        """;

    /// <summary>Links the dev image's packages into /work/poc when it has none, so a build or check the agent runs
    /// resolves them; a folder that has node_modules keeps its own.</summary>
    public async Task LinkAsync(ISandbox sandbox, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        await sandbox.RunStepAsync(Shell(LinkScript, Step.DefaultTimeoutSeconds), null, ct);
    }

    /// <summary>Runs the check in /work/poc and says what it found.</summary>
    public async Task<PocChangeCheckResult> RunAsync(ISandbox sandbox, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        var seconds = config.Current().Preview.CheckTimeoutSeconds;
        var result = await sandbox.RunStepAsync(Shell(CheckScript, seconds), null, ct);
        if (result.TimedOut)
            return new(PocChangeCheckOutcome.Red, $"The check ran longer than {PocPreviewConfig.CheckTimeoutSecondsKey} ({seconds} s) and was stopped.");
        return result.ExitCode switch
        {
            0 => new(PocChangeCheckOutcome.Green, "The check is green."),
            NoScript => new(PocChangeCheckOutcome.Unchecked, "unchecked: the PoC's template has no check script (before 1.2.0)"),
            PackagesDiffer => new(PocChangeCheckOutcome.Unchecked, "unchecked: the PoC's package files differ from the dev image's, whose packages the check uses"),
            NoTemplate => new(PocChangeCheckOutcome.Unchecked, $"unchecked: the build sandbox has no {Template}/node_modules"),
            _ => new(PocChangeCheckOutcome.Red, Head(result.OutputContent ?? result.ErrorMessage)),
        };
    }

    /// <summary>The first lines of a red check's output, where the first error is.</summary>
    public static string Head(string? output)
    {
        var lines = (output ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count == 0) return "The check failed without output.";
        return string.Join('\n', lines.Take(OutputLines)) + (lines.Count > OutputLines ? $"\n… and {lines.Count - OutputLines} more line(s)" : string.Empty);
    }

    private static Step Shell(string script, int seconds) =>
        new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "sh", Args: ["-c", script], TimeoutSeconds: seconds);
}
