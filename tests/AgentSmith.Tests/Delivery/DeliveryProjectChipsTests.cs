using AgentSmith.Contracts.Pocs;
using AgentSmith.Server.Services.Delivery;
using FluentAssertions;

namespace AgentSmith.Tests.Delivery;

/// <summary>2026-12-14-666cf: no chip names a PoC project; an operator's own poc-* project stays one.</summary>
public sealed class DeliveryProjectChipsTests
{
    [Fact]
    public async Task OfAsync_LeavesPocProjectsOut_InNameOrder()
    {
        var chips = new DeliveryProjectChips(new PocProjectsOf("poc-lena"));

        var offered = await chips.OfAsync(["beta", "poc-lena", "poc-ours", "alpha"], CancellationToken.None);

        offered.Should().Equal("alpha", "beta", "poc-ours");
    }

    private sealed class PocProjectsOf(params string[] pocs) : IPocProjects
    {
        public Task<bool> IsAsync(string project, CancellationToken ct) => Task.FromResult(pocs.Contains(project));
    }
}
