using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Delivery;
using FluentAssertions;

namespace AgentSmith.Tests.Delivery;

/// <summary>2026-12-14-666cf: the chips are counted faceted — each dimension under the others' selections.</summary>
public sealed class DeliveryFacetTests
{
    private static readonly DeliveryFacetEntry[] Entries =
    [
        new("code", "alpha", "delivered", "lena", 3),
        new("code", "alpha", "failed", "pickup", 2),
        new("code", "beta", "failed", "lena", 1),
        new("spec", "alpha", null, "lena", 4),
        new("poc", null, "delivered", "Tom", 1),
    ];

    private readonly DeliveryFacetCounter _counter = new();

    [Fact]
    public void Of_NoSelection_CountsEveryRunInEachDimension()
    {
        var facets = _counter.Of(Entries, DeliveryFilter.None, ["alpha", "beta", "gamma"]);

        facets.Kinds.Should().Equal(C("code", 6), C("spec", 4), C("poc", 1));
        facets.Outcomes.Should().Equal(C("delivered", 4), C("failed", 3));
        facets.Projects.Should().Equal(C("alpha", 9), C("beta", 1), C("gamma", 0));
        facets.StartedBy.Should().Equal(C("lena", 8), C("pickup", 2), C("Tom", 1));
    }

    [Fact]
    public void Of_OutcomeSelected_NarrowsTheOtherDimensionsButNotItsOwn()
    {
        var filter = DeliveryFilter.None with { Outcomes = ["failed"] };

        var facets = _counter.Of(Entries, filter, ["alpha", "beta"]);

        facets.Outcomes.Should().Equal(C("delivered", 4), C("failed", 3));
        facets.Kinds.Should().Equal(C("code", 3), C("spec", 0), C("poc", 0));
        facets.Projects.Should().Equal(C("alpha", 2), C("beta", 1));
    }

    [Fact]
    public void Of_ProjectSelected_LeavesThePocRunsOut_AndASelectedStarterStaysAChip()
    {
        var filter = DeliveryFilter.None with { Projects = ["ALPHA"], StartedBy = ["nobody"] };

        var facets = _counter.Of(Entries, filter, ["alpha"]);

        facets.Kinds.Should().Equal(C("code", 0), C("spec", 0), C("poc", 0));
        facets.StartedBy.Should().Contain(C("nobody", 0)).And.Contain(C("lena", 7));
        _counter.Of(Entries, DeliveryFilter.None with { Projects = ["alpha"] }, ["alpha"]).Kinds
            .Should().Contain(C("poc", 0));
    }

    private static DeliveryChipView C(string value, int count) => new(value, count);
}
