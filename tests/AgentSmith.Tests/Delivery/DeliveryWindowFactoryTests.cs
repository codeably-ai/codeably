using AgentSmith.Server.Services.Delivery;
using FluentAssertions;

namespace AgentSmith.Tests.Delivery;

/// <summary>2026-12-14-666cf: a from/to range of UTC dates is a window of its own, beside the period and offset.</summary>
public sealed class DeliveryWindowFactoryTests
{
    private readonly DeliveryWindowFactory _factory = new(new FixedClock());

    [Fact]
    public void Create_Range_SpansTheDaysInclusiveWithDaySlotsAndAPreviousSpanOfTheSameLength()
    {
        var window = _factory.Create(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14))!;

        window.Period.Should().Be("range");
        window.Current.Start.Should().Be(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        window.Current.End.Should().Be(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
        window.Slots.Should().HaveCount(14);
        window.Slots[^1].End.Should().Be(window.Current.End);
        window.Previous.End.Should().Be(window.Current.Start);
        (window.Previous.End - window.Previous.Start).Should().Be(TimeSpan.FromDays(14));
    }

    [Fact]
    public void Create_OneDayRange_HasHourSlots()
    {
        var day = new DateOnly(2026, 12, 14);

        var window = _factory.Create(day, day)!;

        window.Slots.Should().HaveCount(24);
        (window.Current.End - window.Current.Start).Should().Be(TimeSpan.FromDays(1));
    }

    [Fact]
    public void Create_ToBeforeFrom_IsNull() =>
        _factory.Create(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 13)).Should().BeNull();

    [Fact]
    public void Create_RangeAfterTodayOrBeforeTheSwitchReaches_IsNull()
    {
        var today = new DateOnly(2026, 12, 14);

        _factory.Create(today, today.AddDays(1)).Should().BeNull("no run has started after today");
        _factory.Create(_factory.EarliestFrom().AddDays(-1), today).Should().BeNull("the period switch reaches no further back");
        _factory.Create(DateOnly.MinValue, DateOnly.MaxValue).Should().BeNull();
        _factory.Create(_factory.EarliestFrom(), today).Should().NotBeNull();
    }

    [Fact]
    public void EarliestFrom_IsAsFarBackAsAMonthAtTheLargestOffset() =>
        _factory.EarliestFrom().Should().Be(new DateOnly(2026, 12, 14).AddDays(-30 * (DeliveryWindowFactory.MaxOffset + 1)));

    [Fact]
    public void Create_PeriodAndOffset_AreUnchanged()
    {
        var week = _factory.Create("week", 0)!;

        (week.Period, week.Slots.Count).Should().Be(("week", 7));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    }
}
