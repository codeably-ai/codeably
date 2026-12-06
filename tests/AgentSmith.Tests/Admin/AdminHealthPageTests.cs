using AgentSmith.Contracts.Events;
using AgentSmith.Server.Services.Admin.Read;
using FluentAssertions;

namespace AgentSmith.Tests.Admin;

/// <summary>
/// 2026-12-06-11a8: the health read answered the whole system-event ring — 10,000 events, 2.2 MB, mostly poll cycles.
/// It now pages like the other admin reads: newest first, under dialogue.admin_read_limit, by type and an instant.
/// </summary>
public sealed class AdminHealthPageTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private static readonly SystemEvent[] Held = [Poll(0), Skip(1), Poll(2), Skip(3), Poll(4)];

    [Fact]
    public void Page_IsNewestFirstAndBoundedByTheRows()
    {
        var page = AdminHealthTools.Page(Held, type: null, before: null, rows: 2);

        page.Events.Select(e => e.Timestamp).Should().Equal(T0.AddMinutes(4), T0.AddMinutes(3));
        page.Held.Should().Be(5);
        page.NextBefore.Should().Be(T0.AddMinutes(3), "the oldest shown is where the next page starts");
    }

    [Fact]
    public void Page_BeforeAnInstant_ContinuesOlder_AndTheLastPageNamesNoNext()
    {
        var page = AdminHealthTools.Page(Held, type: null, before: T0.AddMinutes(2), rows: 2);

        page.Events.Select(e => e.Timestamp).Should().Equal(T0.AddMinutes(1), T0);
        page.NextBefore.Should().BeNull();
    }

    [Fact]
    public void Page_ByType_ShowsOnlyThatType()
    {
        var page = AdminHealthTools.Page(Held, type: "TicketSkipped", before: null, rows: 10);

        page.Events.Should().OnlyContain(e => e.Type == SystemEventType.TicketSkipped).And.HaveCount(2);
    }

    private static PollCycleStartedEvent Poll(int minute) => new("tracker:t", "t", 60, T0.AddMinutes(minute));

    private static TicketSkippedEvent Skip(int minute) =>
        new("tracker:t", "t", "1", TicketSkipReason.ZeroMatch, "no trigger", T0.AddMinutes(minute));
}
