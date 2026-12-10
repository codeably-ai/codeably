using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Sandbox.Wire;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-10-0bceb: the check before a push — green, red with the start of its output, or unchecked with why.</summary>
public sealed class PocChangeCheckTests
{
    [Theory]
    [InlineData(0, PocChangeCheckOutcome.Green)]
    [InlineData(1, PocChangeCheckOutcome.Red)]
    [InlineData(2, PocChangeCheckOutcome.Red)]
    [InlineData(3, PocChangeCheckOutcome.Unchecked)]
    [InlineData(4, PocChangeCheckOutcome.Unchecked)]
    [InlineData(5, PocChangeCheckOutcome.Unchecked)]
    public async Task Run_ReadsTheScriptsExitCode(int exit, PocChangeCheckOutcome outcome)
    {
        var sandbox = new RecordingBuildSandbox().Answer(_ => true, "error TS2322", exit);

        (await new PocChangeCheck(new PocsConfigSource()).RunAsync(sandbox, CancellationToken.None)).Outcome.Should().Be(outcome);
        sandbox.Steps.Single().TimeoutSeconds.Should().Be(120, "pocs.preview.check_timeout_seconds' default");
    }

    [Fact]
    public async Task Run_TheScript_RunsTheTemplatesCheck_OnlyWithTheDevImagesPackages()
    {
        var sandbox = new RecordingBuildSandbox();

        await new PocChangeCheck(new PocsConfigSource()).RunAsync(sandbox, CancellationToken.None);

        sandbox.Steps.Single().Args![1].Should().Contain("cmp -s \"$f\" \"/opt/poc-app/$f\"").And.Contain("npm run --silent check 2>&1");
    }

    [Fact]
    public async Task Run_ACheckPastItsTime_IsRed_AndNamesTheKey()
    {
        var sandbox = new TimedOutSandbox();

        var result = await new PocChangeCheck(new PocsConfigSource()).RunAsync(sandbox, CancellationToken.None);

        result.Outcome.Should().Be(PocChangeCheckOutcome.Red);
        result.Said.Should().Contain("pocs.preview.check_timeout_seconds (120 s)");
    }

    [Fact]
    public void Head_KeepsTheFirstLines_AndCountsTheRest()
    {
        var output = string.Join('\n', Enumerable.Range(1, 50).Select(i => $"error {i}"));

        var head = PocChangeCheck.Head(output);

        head.Should().StartWith("error 1\n").And.Contain("error 40").And.NotContain("error 41").And.EndWith("and 10 more line(s)");
        PocChangeCheck.Head("  \n").Should().Be("The check failed without output.");
    }

    [Fact]
    public async Task Link_IsOneGuardedStep()
    {
        var sandbox = new RecordingBuildSandbox();

        await new PocChangeCheck(new PocsConfigSource()).LinkAsync(sandbox, CancellationToken.None);

        sandbox.Steps.Single().Args![1].Should().StartWith("[ -d /opt/poc-app/node_modules ] || exit 0");
    }

    private sealed class TimedOutSandbox : AgentSmith.Contracts.Sandbox.ISandbox
    {
        public string JobId => "build-1";

        public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken) =>
            Task.FromResult(new StepResult(StepResult.CurrentSchemaVersion, step.StepId, -1, true, 120, "timed out", null));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
