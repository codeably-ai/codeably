using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Server.ChatThreads;
using AgentSmith.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-08-c513a: a design turn that ends without a line for the chat thread still ends its wait there.</summary>
public sealed class SpecDialogTurnSettledTests : IDisposable
{
    private readonly ChatThreadRig _rig = new();
    private readonly Mock<IChatThreadMirror> _mirror = new();

    public void Dispose() => _rig.Dispose();

    private SpecDialogMessenger Messenger() => new([], NullLogger<SpecDialogMessenger>.Instance, _mirror.Object);

    [Fact]
    public async Task SpecDialogTurnEnding_Cancelled_SettlesTheThread()
    {
        var harness = new AgentSmith.Tests.TestSupport.SpecDialogDecisionHarness(_rig.Context, messenger: Messenger());
        var state = await harness.OpenAsync(DispatcherDefaults.PlatformDashboard, "d1");
        var ending = new SpecDialogTurnEnding(null!, harness.Notices, new SpecDialogReplyComposer(),
            NullLogger<SpecDialogTurnEnding>.Instance);

        await ending.CancelledAsync(state, "run-1");

        _mirror.Verify(m => m.SettledAsync("d1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SpecDialogMessenger_EmptyReply_SettlesTheThread()
    {
        await Messenger().SendReplyAsync(DispatcherDefaults.PlatformDashboard, "d1", "d1", string.Empty, default);

        _mirror.Verify(m => m.SettledAsync("d1", It.IsAny<CancellationToken>()), Times.Once);
        _mirror.Verify(m => m.ReplyAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SpecDialogMessenger_Settled_NamesTheDialog()
    {
        await Messenger().SettledAsync("d1", string.Empty, default);

        _mirror.Verify(m => m.SettledAsync("d1", It.IsAny<CancellationToken>()), Times.Once);
    }
}
