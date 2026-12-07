using AgentSmith.Server.Models;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: a direct message from an unlinked account carries the link and is then handled as before; a
/// channel message, or an installation that cannot link, sends no link. 2026-12-06-d153c: "as before" is the thread
/// window, the only spec-dialog route a chat message has left.
/// </summary>
public sealed class ChatLinkDispatchTests : IDisposable
{
    private readonly ChatLinkRig _link = new();
    private readonly ChatRunHarness _chat = new();
    private readonly Mock<IChatThreadWindow> _window = new();

    public ChatLinkDispatchTests() =>
        _window.Setup(w => w.TryMessageAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

    public void Dispose()
    {
        _chat.Dispose();
        _link.Dispose();
    }

    [Fact]
    public async Task SlackMessageDispatcher_UnlinkedUserInDirectMessage_GetsLinkAndIsHandled()
    {
        await DispatchAsync(isDirectMessage: true);

        _link.Sent.Should().ContainSingle().Which.Text.Should().Contain("/link-chat?link=");
        _link.Sent[0].Channel.Should().Be("C1", "the link answers in the direct message itself");
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_UnlinkedUserInChannel_IsHandledAsToday()
    {
        await DispatchAsync(isDirectMessage: false);

        _link.Sent.Should().BeEmpty();
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_NoDashboardUrl_OffersNoLink()
    {
        _link.Config.Dialogue.DashboardUrl = null;

        await DispatchAsync(isDirectMessage: true);

        _link.Sent.Should().BeEmpty();
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_NoMasterKey_OffersNoLink()
    {
        _link.Key = null;

        await DispatchAsync(isDirectMessage: true);

        _link.Sent.Should().BeEmpty();
        Handled();
    }

    private async Task DispatchAsync(bool isDirectMessage)
    {
        var dispatcher = new SlackMessageDispatcher(null!, null!, null!, null!, null!, null!, null!, null!,
            _chat.Get<ChatRunAnswerRouter>(), new PlatformAdapters([_link.Adapter.Object], NullLogger<PlatformAdapters>.Instance),
            NullLogger<SlackMessageDispatcher>.Instance, _link.Offer(), _window.Object);

        await dispatcher.DispatchAsync("what about the parser?", "U1", "C1", CancellationToken.None, Thread,
            AgentSmith.Server.Services.DispatcherDefaults.PlatformSlack, isDirectMessage: isDirectMessage);
    }

    private const string Thread = "th-d153a";

    private void Handled() => _window.Verify(w => w.TryMessageAsync(
        It.Is<ChatThreadMessage>(m => m.Text == "what about the parser?"), It.IsAny<CancellationToken>()),
        Times.Once, "the message reaches the thread window as before");
}
