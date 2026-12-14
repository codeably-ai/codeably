using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Delivery;
using FluentAssertions;

namespace AgentSmith.Tests.Delivery;

/// <summary>2026-12-14-666cf: where a run's time went, from its launches and its steps' sums.</summary>
public sealed class DeliveryTimeSplitTests
{
    private static readonly DateTimeOffset T = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);
    private readonly DeliveryTimeSplitter _splitter = new();

    [Fact]
    public void Of_ParkedAndRelaunchedRun_CountsEveryLaunchAndTheWaitBetween()
    {
        var run = Row("r1", "success", T.AddMinutes(90), "code");
        DeliverySegmentRow[] launches =
        [
            new("r1", T, T.AddMinutes(20), "waiting_for_input"),
            new("r1", T.AddMinutes(50), T.AddMinutes(60), "queued"),
            new("r1", T.AddMinutes(70), T.AddMinutes(90), "success"),
        ];
        DeliveryStepSum[] steps = [new("r1", false, 2400, 600_000, 300_000)];

        var split = _splitter.Of(run, 1200, steps, launches, T.AddHours(5));

        split.Should().Be(new DeliveryTimeSplitView(600, 300, 1800, 0, 2100),
            "50 active minutes over three launches, a 30-minute park, the 10-minute capacity wait nowhere");
        split.Largest.Should().Be("other");
    }

    [Fact]
    public void Of_PocDeploy_CountsItsCiAndDeployStepsLessTheirModelAndSandboxTime()
    {
        var run = Row("r2", "success", T.AddMinutes(30), "poc-deploy");
        DeliveryStepSum[] steps = [new("r2", true, 1200, 60_000, 120_000), new("r2", false, 300, 30_000, 0)];

        var split = _splitter.Of(run, 1800, steps, [new("r2", T, T.AddMinutes(30), "success")], T.AddHours(1));

        split.CiDeploySeconds.Should().Be(1020);
        split.OtherSeconds.Should().Be(1800 - 90 - 120 - 1020);
    }

    [Fact]
    public void Of_MeasuresAboveTheActiveTime_LeaveOtherAtZero_AndACodeRunHasNoCiPart()
    {
        var run = Row("r3", "success", T.AddMinutes(10), "code");

        var split = _splitter.Of(run, 600, [new("r3", false, 600, 900_000, 0)], [new("r3", T, T.AddMinutes(10), "success")], T);

        (split.OtherSeconds, split.CiDeploySeconds).Should().Be((0, 0));
    }

    [Fact]
    public void Of_StillParked_WaitsUntilNow_AndNoLaunchRowsCountsTheAgentSeconds()
    {
        var parked = Row("r4", "waiting_for_input", T.AddMinutes(10), "code");
        var old = Row("r5", "success", T.AddMinutes(10), "code");

        _splitter.Of(parked, 0, [], [new("r4", T, T.AddMinutes(10), "waiting_for_input")], T.AddMinutes(40))
            .WaitingSeconds.Should().Be(1800);
        _splitter.Of(old, 600, [], [], T).OtherSeconds.Should().Be(600);
    }

    [Fact]
    public void Plus_SumsEveryPart() =>
        new DeliveryTimeSplitView(1, 2, 3, 4, 5).Plus(new(1, 1, 1, 1, 1)).TotalSeconds.Should().Be(20);

    private static DeliveryAttemptRow Row(string id, string status, DateTimeOffset finished, string pipeline) =>
        new(id, "alpha", "T-1", null, status, null, T, finished, null, 1m, null, pipeline);
}
