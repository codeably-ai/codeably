using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-06-d153c: the card's chat half is gone; the page is still pushed the card, named by the proposal id.</summary>
public sealed class SpecDialogChatCardTests
{
    [Fact]
    public async Task SpecDialogChatCard_Dashboard_StillPushesQuestion()
    {
        var page = new Mock<IPlatformAdapter>();
        page.SetupGet(a => a.Platform).Returns(DispatcherDefaults.PlatformDashboard);
        var card = new SpecDialogChatCard(
            new SpecDialogMessenger([page.Object], NullLogger<SpecDialogMessenger>.Instance), new SpecDialogOutcomeComposer());

        await card.PostAsync(State(), new SpecOutcome(new SpecDraft("p1", "goal of p1", "spec: p1", [])), "proposal-1", default);

        page.Verify(a => a.AskTypedQuestionAsync("d-1",
            It.Is<DialogQuestion>(q => q.QuestionId == "proposal-1" && q.Type == QuestionType.Approval),
            "d-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    private static ConversationState State() => new()
    {
        JobId = "s-1", ChannelId = "d-1", ThreadId = "d-1", UserId = "U1", Platform = DispatcherDefaults.PlatformDashboard,
        Project = "sample", TicketId = string.Empty, StartedAt = DateTimeOffset.UtcNow,
    };
}
