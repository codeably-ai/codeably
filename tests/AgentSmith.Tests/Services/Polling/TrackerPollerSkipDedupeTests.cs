using AgentSmith.Application.Services.Polling;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;
using static AgentSmith.Tests.Services.Polling.TrackerPollerTests;

namespace AgentSmith.Tests.Services.Polling;

/// <summary>
/// 2026-12-07-b471a: a ticket whose skip outcome did not change since the last cycle is not
/// published again; the cycle counts stay exact every cycle.
/// </summary>
public sealed class TrackerPollerSkipDedupeTests
{
    [Fact]
    public async Task OneCycle_ZeroMatch_PublishesScannedThenSkipped()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        harness.WithPendingTickets(MakeTicket("1", labels: ["spec:approved"]));

        await harness.Build().PollAsync(CancellationToken.None);

        harness.Events.Events.Select(e => e.Type).Should().Equal(SystemEventType.TicketScanned, SystemEventType.TicketSkipped);
        Skips(harness).Single().Reason.Should().Be(TicketSkipReason.ZeroMatch);
    }

    [Fact]
    public async Task SameZeroMatchTwice_PublishesOnce_CountsBothCycles()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        harness.WithPendingTickets(MakeTicket("1", labels: ["spec:approved"]));
        var poller = harness.Build();

        var first = await poller.PollAsync(CancellationToken.None);
        var second = await poller.PollAsync(CancellationToken.None);

        Scans(harness).Should().HaveCount(1);
        Skips(harness).Should().HaveCount(1);
        first.ZeroMatched.Should().Be(1);
        second.Should().Be(first);
    }

    [Fact]
    public async Task SameStatusFilterTwice_PublishesOnce_CountsBothCycles()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        harness.WithTaggedProject("alpha", "alpha-tag", triggerStatuses: ["open"]);
        harness.WithPendingTickets(MakeTicket("1", labels: ["alpha-tag"], status: "closed"));
        var poller = harness.Build();

        var first = await poller.PollAsync(CancellationToken.None);
        var second = await poller.PollAsync(CancellationToken.None);

        Skips(harness).Should().ContainSingle().Which.Reason.Should().Be(TicketSkipReason.StatusFilter);
        Scans(harness).Should().HaveCount(1);
        first.StatusFiltered.Should().Be(1);
        second.StatusFiltered.Should().Be(1);
    }

    [Fact]
    public async Task ChangedLabels_PublishAgain()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        harness.WithPendingTickets(MakeTicket("1", labels: ["spec:approved"]));
        var poller = harness.Build();

        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets(MakeTicket("1", labels: ["spec:approved", "other"]));
        await poller.PollAsync(CancellationToken.None);

        Skips(harness).Should().HaveCount(2);
        Skips(harness)[1].Detail.Should().Contain("other");
    }

    [Fact]
    public async Task GoneForAnEmptyCycle_ThenBack_PublishesAgain()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        var ticket = MakeTicket("1", labels: ["spec:approved"]);
        var poller = harness.Build();

        harness.WithPendingTickets(ticket);
        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets();
        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets(ticket);
        await poller.PollAsync(CancellationToken.None);

        Skips(harness).Should().HaveCount(2);
    }

    [Fact]
    public async Task GoneWhileOthersPolled_ThenBack_PublishesAgain()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        var ticket = MakeTicket("1", labels: ["spec:approved"]);
        var other = MakeTicket("2", labels: ["stray"]);
        var poller = harness.Build();

        harness.WithPendingTickets(ticket, other);
        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets(other);
        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets(ticket, other);
        await poller.PollAsync(CancellationToken.None);

        Skips(harness).Where(s => s.TicketId == "1").Should().HaveCount(2);
        Skips(harness).Where(s => s.TicketId == "2").Should().HaveCount(1);
    }

    [Fact]
    public async Task SkipThenSpawnThenSameSkip_PublishesAgain()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        harness.WithTaggedProject("alpha", "alpha-tag", triggerStatuses: ["open"]);
        var poller = harness.Build();

        harness.WithPendingTickets(MakeTicket("1", labels: ["alpha-tag"], status: "closed"));
        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets(MakeTicket("1", labels: ["alpha-tag"], status: "open"));
        await poller.PollAsync(CancellationToken.None);
        harness.WithPendingTickets(MakeTicket("1", labels: ["alpha-tag"], status: "closed"));
        await poller.PollAsync(CancellationToken.None);

        Skips(harness).Should().HaveCount(2);
        harness.SpawnCallCount.Should().Be(1);
    }

    [Fact]
    public async Task SpawnedTicket_ScansEveryCycle()
    {
        var harness = new Harness().WithSharedTracker(TrackerType.GitHub);
        harness.WithTaggedProject("alpha", "alpha-tag");
        harness.WithPendingTickets(MakeTicket("1", labels: ["alpha-tag"]));
        var poller = harness.Build();

        await poller.PollAsync(CancellationToken.None);
        await poller.PollAsync(CancellationToken.None);

        Scans(harness).Should().HaveCount(2);
        harness.Events.Events.OfType<TicketTriggeredEvent>().Should().HaveCount(2);
    }

    private static List<TicketSkippedEvent> Skips(Harness h) => [.. h.Events.Events.OfType<TicketSkippedEvent>()];
    private static List<TicketScannedEvent> Scans(Harness h) => [.. h.Events.Events.OfType<TicketScannedEvent>()];
}

/// <summary>2026-12-07-b471a: the memory answers "unchanged" only against the last completed cycle.</summary>
public sealed class PollOutcomeMemoryTests
{
    private static readonly TicketSkip[] ZeroMatch = [new(TicketSkipReason.ZeroMatch, "labels=[a]")];

    [Fact]
    public void SkipsUnchanged_OnlyAfterACompletedCycleWithTheSameSkips()
    {
        var memory = new PollOutcomeMemory();
        memory.BeginCycle();
        memory.SkipsUnchanged("1", ZeroMatch).Should().BeFalse();
        memory.EndCycle();

        memory.BeginCycle();
        memory.SkipsUnchanged("1", ZeroMatch).Should().BeTrue();
        memory.SkipsUnchanged("2", []).Should().BeFalse();
    }

    [Fact]
    public void AbsentTicket_IsDropped_AndAnUnfinishedCycleKeepsTheLastOne()
    {
        var memory = new PollOutcomeMemory();
        memory.BeginCycle();
        memory.SkipsUnchanged("1", ZeroMatch);
        memory.EndCycle();

        memory.BeginCycle(); // never ended: the last completed cycle still stands
        memory.BeginCycle();
        memory.SkipsUnchanged("1", ZeroMatch).Should().BeTrue();

        memory.BeginCycle();
        memory.EndCycle(); // ticket 1 absent
        memory.BeginCycle();
        memory.SkipsUnchanged("1", ZeroMatch).Should().BeFalse();
    }

    [Fact]
    public void ClaimableUnchanged_ComparesTheLine()
    {
        var memory = new PollOutcomeMemory();
        memory.BeginCycle();
        memory.ClaimableUnchanged("1", "open||pending-tag-query").Should().BeFalse();
        memory.EndCycle();

        memory.BeginCycle();
        memory.ClaimableUnchanged("1", "open||pending-tag-query").Should().BeTrue();
        memory.ClaimableUnchanged("2", "open||pending-tag-query").Should().BeFalse();
        memory.EndCycle();

        memory.BeginCycle();
        memory.ClaimableUnchanged("1", "closed||pending-tag-query").Should().BeFalse();
    }
}
