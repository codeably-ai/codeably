using System.ComponentModel;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-07-77d3f: a PoC conversation's file and shell tools — read_file, write_file, edit_file, delete_file and
/// run_command, every one inside /work/poc of the conversation's build sandbox, which holds the PoC's files and no
/// credential. Replaces DesignWorkToolHost and the draft-file tools for poc-build. 2026-12-10-0bcec: read_file also reads the
/// person's uploads under /work/uploads; run_command is a shell and can write anywhere in the sandbox, as before.
/// </summary>
internal sealed class PocBuildToolHost(PocBuildTurn turn, int? runCommandTimeoutSeconds) : IToolHost
{
    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? stage, string? investigatorMode)
    {
        _ = stage;
        _ = investigatorMode;
        return
        [
            AIFunctionFactory.Create(ReadFile, name: "read_file"), AIFunctionFactory.Create(WriteFile, name: "write_file"),
            AIFunctionFactory.Create(EditFile, name: "edit_file"), AIFunctionFactory.Create(DeleteFile, name: "delete_file"),
            AIFunctionFactory.Create(RunCommand, name: "run_command"),
        ];
    }

    [Description("Reads a file of the PoC, by its path relative to /work/poc, or a file the person uploaded, by its absolute "
        + "path under /work/uploads. Returns its text, with line numbers when asked.")]
    public Task<string> ReadFile(
        [Description("The path, relative to /work/poc, or absolute under /work/uploads.")] string path,
        [Description("Optional first line, 1-based.")] int? start_line = null,
        [Description("Optional number of lines.")] int? line_count = null,
        CancellationToken ct = default)
    {
        // 2026-12-10-0bcec: the uploads are read, never written: write, edit and delete stay on /work/poc.
        if (PocBuildPaths.Readable(path) is not { } at) return Task.FromResult(PocBuildPaths.Unreadable(path));
        if (at.Contains('\'', StringComparison.Ordinal)) return Task.FromResult($"Error: '{path}' holds a quote; name the file without one.");
        return Runner() is { } runner ? runner.ReadAsync(at, start_line, line_count, withLineNumbers: true, ct) : Task.FromResult(NoSandbox());
    }

    [Description("Writes a whole file of the PoC, creating it and its folders when new. The preview shows it once the turn pushes, or show_changes does.")]
    public Task<string> WriteFile(
        [Description("The path, relative to /work/poc.")] string path,
        [Description("The file's whole content.")] string content,
        CancellationToken ct = default) =>
        OnFile(path, (runner, at) => runner.WriteAsync(at, content ?? string.Empty, ct));

    [Description("Replaces one exact passage of a file of the PoC. old_text must occur exactly once.")]
    public Task<string> EditFile(
        [Description("The path, relative to /work/poc.")] string path,
        [Description("The exact text to replace; it must occur once.")] string old_text,
        [Description("The text to put in its place.")] string new_text,
        CancellationToken ct = default) =>
        OnFile(path, async (runner, at) =>
        {
            var text = await runner.ReadAsync(at, null, null, withLineNumbers: false, ct);
            if (text.StartsWith("Error:", StringComparison.Ordinal)) return text;
            var first = string.IsNullOrEmpty(old_text) ? -1 : text.IndexOf(old_text, StringComparison.Ordinal);
            if (first < 0) return $"Error: old_text does not occur in '{path}'.";
            if (text.IndexOf(old_text, first + 1, StringComparison.Ordinal) >= 0) return $"Error: old_text occurs more than once in '{path}'; quote more of it.";
            return await runner.WriteAsync(at, string.Concat(text.AsSpan(0, first), new_text ?? string.Empty, text.AsSpan(first + old_text.Length)), ct);
        });

    [Description("Deletes a file of the PoC.")]
    public Task<string> DeleteFile([Description("The path, relative to /work/poc.")] string path, CancellationToken ct = default) =>
        OnFile(path, (runner, at) => runner.RunAsync($"rm -f -- '{at}'", null, ct));

    [Description("Runs a shell command (/bin/sh -c) in /work/poc of the PoC's build sandbox: npm install, a build, the tests. "
        + "The sandbox holds the PoC's files and no credential; it stays for the conversation's next turn. Returns exit_code, elapsed_ms, stdout and stderr.")]
    public Task<string> RunCommand(
        [Description("The shell command; it starts in /work/poc.")] string command,
        [Description("Seconds before the command is stopped; clamped to the operator's step cap.")] int? timeout_seconds = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command)) return Task.FromResult("Error: the command is empty.");
        if (Runner() is not { } runner) return Task.FromResult(NoSandbox());
        return runner.RunAsync($"mkdir -p {PocBuildPaths.Root} && cd {PocBuildPaths.Root} && {command}", timeout_seconds, ct);
    }

    private Task<string> OnFile(string path, Func<SandboxStepRunner, string, Task<string>> act)
    {
        if (PocBuildPaths.Relative(path) is not { } relative) return Task.FromResult(PocBuildPaths.Outside(path));
        if (relative.Contains('\'', StringComparison.Ordinal)) return Task.FromResult($"Error: '{path}' holds a quote; name the file without one.");
        return Runner() is { } runner ? act(runner, PocBuildPaths.Absolute(relative)) : Task.FromResult(NoSandbox());
    }

    private SandboxStepRunner? Runner() =>
        turn.Sandbox is { } sandbox ? new SandboxStepRunner(sandbox.Sandbox, runCommandTimeoutSeconds) : null;

    private string NoSandbox() => $"Error: {turn.Refusal ?? "this turn has no build sandbox."}";
}
