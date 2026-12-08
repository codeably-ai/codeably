using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-07-a771d: '#12' as people write it is ticket 12 to the tracker, whichever path opened it.</summary>
public sealed class TicketConversationBinderTests
{
    [Fact]
    public async Task TicketConversationBinder_HashTicket_AsksTheTrackerForTheBareNumber()
    {
        var asked = new List<string>();
        var tracker = new Mock<ITicketProvider>();
        tracker.Setup(t => t.GetTicketAsync(It.IsAny<TicketId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TicketId id, CancellationToken _) =>
            {
                asked.Add(id.Value);
                return new Ticket(id, "Login fails", "d", null, "Active", "GitHub");
            });
        var providers = new Mock<ITicketProviderFactory>();
        providers.Setup(f => f.Create(It.IsAny<TrackerConnection>())).Returns(tracker.Object);
        var binder = new TicketConversationBinder(providers.Object, null!, NullLogger<TicketConversationBinder>.Instance);

        var binding = await binder.BindingForAsync(new ResolvedProject { Name = "shop" }, " #12 ", CancellationToken.None);

        asked.Should().Equal("12");
        binding.Should().NotBeNull();
        binding!.TicketId.Should().Be("12");
    }
}
