using AgentSmith.Contracts.Models;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Server.ChatThreads;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-08-c513b: a design turn's reply leaves as the model's, so a Slack thread showing it gets mrkdwn.</summary>
public sealed class SpecDialogTurnDeliveryReplyTests : IDisposable
{
    private readonly ChatThreadRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task SpecDialogTurnDelivery_Reply_IsSentAsTheModels()
    {
        var mirror = new Mock<IChatThreadMirror>();
        var messenger = new SpecDialogMessenger([], NullLogger<SpecDialogMessenger>.Instance, mirror.Object);
        var harness = new SpecDialogDecisionHarness(_rig.Context, messenger: messenger);
        var state = await harness.OpenAsync(DispatcherDefaults.PlatformDashboard, "d1");
        var turns = new Mock<ISpecDialogTurnRunner>();
        turns.Setup(t => t.RunTurnAsync(It.IsAny<ConversationState>(), It.IsAny<TurnPoster>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SpecDialogTurnResult.On("**done**", new AnswerOutcome()));
        var delivery = new SpecDialogTurnDelivery(turns.Object,
            SilentTurnKeeper.Over(harness.Repository, harness.Sessions, _rig.Context), messenger, harness.Flow());

        await delivery.RunAsync(state, "C1", "d1", DispatcherDefaults.PlatformDashboard, new TurnPoster("U1", true), default);

        mirror.Verify(m => m.ReplyAsync("d1", "**done**", It.IsAny<CancellationToken>()), Times.Once);
        mirror.Verify(m => m.TextAsync(It.IsAny<string>(), "**done**", It.IsAny<CancellationToken>()), Times.Never);
    }
}
