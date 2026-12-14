using AgentSmith.Server.Services.Delivery;
using FluentAssertions;

namespace AgentSmith.Tests.Delivery;

/// <summary>2026-12-14-666cf: the Delivery filter parameters, and a value the page does not know named in the error.</summary>
public sealed class DeliveryFilterParserTests
{
    private readonly DeliveryFilterParser _parser = new();

    [Fact]
    public void Parse_EveryParameter_IsTheFilter()
    {
        var (filter, error) = _parser.Parse(
            "  checkout ", ["code", "poc", "code"], ["failed"], ["alpha"], ["lena"], "2026-12-01", "2026-12-14");

        error.Should().BeNull();
        filter!.Q.Should().Be("checkout");
        filter.Kinds.Should().Equal("code", "poc");
        (filter.Outcomes.Single(), filter.Projects.Single(), filter.StartedBy.Single()).Should().Be(("failed", "alpha", "lena"));
        (filter.From, filter.To).Should().Be((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14)));
        filter.Wants("spec").Should().BeFalse();
    }

    [Fact]
    public void Parse_Nothing_FiltersNothing()
    {
        var (filter, _) = _parser.Parse(null, null, null, null, null, null, null);

        filter.Should().BeEquivalentTo(AgentSmith.Server.Models.DeliveryFilter.None);
        filter!.Wants("spec").Should().BeTrue();
    }

    [Theory]
    [InlineData("year", null, null, null, "kind")]
    [InlineData(null, "lost", null, null, "outcome")]
    [InlineData(null, null, "12/01/2026", "2026-12-14", "from")]
    [InlineData(null, null, null, "2026-12-14", "from")]
    [InlineData(null, null, "2026-12-01", null, "to")]
    [InlineData(null, null, "2026-12-14", "2026-12-01", "to")]
    public void Parse_BadValue_NamesTheParameter(string? kind, string? outcome, string? from, string? to, string named)
    {
        var (filter, error) = _parser.Parse(
            null, kind is null ? null : [kind], outcome is null ? null : [outcome], null, null, from, to);

        filter.Should().BeNull();
        error.Should().StartWith(named);
    }
}
