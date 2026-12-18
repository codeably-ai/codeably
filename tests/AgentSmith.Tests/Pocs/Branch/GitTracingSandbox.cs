using System.Text.Json;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-17-5712: a sandbox whose git steps write git's trace2 events to one file, so a test can count the
/// fetches git started on its own — a lazy blob fetch is a 'git fetch' child of the command that reads a missing blob.</summary>
internal sealed class GitTracingSandbox(ISandbox inner, string trace) : ISandbox
{
    public string JobId => inner.JobId;

    public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken ct) =>
        inner.RunStepAsync(step.Command == "git"
            ? step with { Env = new Dictionary<string, string>(step.Env ?? new Dictionary<string, string>()) { ["GIT_TRACE2_EVENT"] = trace } }
            : step, progress, ct);

    public ValueTask DisposeAsync() => inner.DisposeAsync();

    /// <summary>The 'git fetch' children the traced commands started.</summary>
    internal static int FetchesStarted(string trace) =>
        File.ReadAllLines(trace).Select(line => JsonDocument.Parse(line).RootElement)
            .Count(e => e.GetProperty("event").GetString() == "child_start"
                && e.GetProperty("argv").EnumerateArray().Any(a => a.GetString() == "fetch"));
}
