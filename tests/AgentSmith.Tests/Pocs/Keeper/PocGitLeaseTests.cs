using AgentSmith.Application.Services.Pocs.Keeper;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>
/// 2026-12-17-3524a: a lease's steps run in a folder of its own, made when it opens and removed when it ends; a lease whose
/// step was cancelled is released only once that step has answered, because the agent may still be running it.
/// </summary>
public sealed class PocGitLeaseTests
{
    [Fact]
    public async Task PocGitLease_Steps_RunInTheirOwnFolder_AndDisposeRemovesIt()
    {
        var pod = new FakeKeptPod("job-1");
        bool? released = null;
        var lease = new PocGitLease(pod, healthy => { released = healthy; return ValueTask.CompletedTask; }, NullLogger.Instance);

        await lease.OpenAsync(default);
        await lease.RunStepAsync(Git("status"), null, default);
        await lease.RunStepAsync(Git("rev-parse") with { WorkingDirectory = "/work" }, null, default);
        await lease.DisposeAsync();

        var folder = lease.WorkDirectory;
        folder.Should().StartWith("/work/jobs/");
        pod.Steps[0].Command.Should().Be("mkdir");
        pod.Steps[0].Args.Should().Equal("-p", folder["/work/".Length..]);
        pod.Steps[1].WorkingDirectory.Should().Be(folder, "a step that names no folder runs in the lease's");
        pod.Steps[2].WorkingDirectory.Should().Be("/work", "an absolute folder is the caller's");
        pod.Steps[3].Command.Should().Be("rm");
        pod.Steps[3].Args.Should().Equal("-rf", folder["/work/".Length..]);
        released.Should().BeTrue();
    }

    [Fact]
    public async Task PocGitLease_CancelledStep_WaitsForItsResult()
    {
        var pod = new FakeKeptPod("job-1") { Blocking = "git" };
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new PocGitLease(pod, healthy => { released.TrySetResult(healthy); return ValueTask.CompletedTask; }, NullLogger.Instance);
        await lease.OpenAsync(default);
        using var cancel = new CancellationTokenSource();

        var step = lease.RunStepAsync(Git("clone") with { TimeoutSeconds = 900 }, null, cancel.Token);
        await cancel.CancelAsync();
        await FluentActions.Awaiting(() => step).Should().ThrowAsync<OperationCanceledException>();
        var disposing = lease.DisposeAsync().AsTask();
        (await TestWaits.ReachedAsync(() => { lock (pod.Steps) return pod.Steps[^1].Command == "rm"; })).Should().BeTrue("the removal is pushed");

        released.Task.IsCompleted.Should().BeFalse("the agent still runs the cancelled clone");
        pod.Finish();
        await disposing;
        (await released.Task).Should().BeTrue();
        pod.Steps[^1].TimeoutSeconds.Should().BeGreaterThan(900, "the removal waits out the cancelled step's time as well as its own");
    }

    private static Step Git(string verb) =>
        new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "git", Args: [verb]);
}
