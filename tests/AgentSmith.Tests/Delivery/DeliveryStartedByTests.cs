using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Delivery;
using FluentAssertions;

namespace AgentSmith.Tests.Delivery;

/// <summary>2026-12-14-666cf: who started a run — a person when known, else the trigger.</summary>
public sealed class DeliveryStartedByTests
{
    private readonly DeliveryStartedBy _startedBy = new();

    [Theory]
    [InlineData("lena", "pickup", "webhook", null, "lena")]
    [InlineData(null, "pickup", "webhook", null, "pickup")]
    [InlineData(" ", null, "webhook", null, "webhook")]
    [InlineData(null, null, null, null, "unknown")]
    [InlineData("lena", "pickup", null, "Tom", "Tom")]
    public void Of_Row_IsThePersonElseTheTrigger(string? actor, string? channel, string? trigger, string? person, string expected)
    {
        var row = new DeliveryAttemptRow("r1", "alpha", "T-1", null, "success", null, DateTimeOffset.UnixEpoch, null, null, 0m,
            channel, "code", actor, trigger);

        _startedBy.Of(row, person).Should().Be(expected);
    }

    [Fact]
    public void Of_GroupedColumns_ReadAsTheRowDoes()
    {
        _startedBy.OfColumns(null, "pickup").Should().Be("pickup");
        _startedBy.OfColumns("Tom", "pickup").Should().Be("Tom");
        _startedBy.OfColumns(null, null).Should().Be(DeliveryStartedBy.Unknown);
    }
}
