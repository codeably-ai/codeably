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
        await DispatchAsync(ChatEventKind.DirectMessage);

        _link.Sent.Should().ContainSingle().Which.Text.Should().Contain("/link-chat#link=");
        _link.Sent[0].Channel.Should().Be("C1", "the link answers in the direct message itself");
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_UnlinkedUserInChannel_IsHandledAsToday()
    {
        await DispatchAsync(ChatEventKind.ChannelMessage);

        _link.Sent.Should().BeEmpty();
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_NoDashboardUrl_OffersNoLink()
    {
        _link.Config.Dialogue.DashboardUrl = null;

        await DispatchAsync(ChatEventKind.DirectMessage);

        _link.Sent.Should().BeEmpty();
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_NoMasterKey_OffersNoLink()
    {
        _link.Key = null;

        await DispatchAsync(ChatEventKind.DirectMessage);

        _link.Sent.Should().BeEmpty();
        Handled();
    }

    [Fact]
    public async Task SlackMessageDispatcher_ConfirmationCodeInDirectMessage_CompletesAndIsNotDispatched()
    {
        await _link.Offer().OfferInDirectMessageAsync(new ChatAccount("slack", "U1"), "C1", CancellationToken.None);
        var confirmed = await _link.Confirmation().ConfirmAsync(_link.Person("alice"), _link.LastCode()!, "alice", CancellationToken.None);
        _link.Sent.Clear();

        await DispatchAsync(ChatEventKind.DirectMessage, confirmed.Link!.ConfirmationCode!);

        _link.Sent.Should().ContainSingle().Which.Text.Should().StartWith("Linked: this Slack account now acts as alice");
        (await _link.Principals().OfAsync("slack", "U1", CancellationToken.None)).State.Should().Be(ChatLinkState.Linked);
        _window.Verify(w => w.TryMessageAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>()),
            Times.Never, "the code finishes the link and is no message for a conversation or the front desk");
    }

    private async Task DispatchAsync(ChatEventKind kind, string text = "what about the parser?")
    {
        var dispatcher = new SlackMessageDispatcher(
            _chat.Get<ChatRunAnswerRouter>(), Mock.Of<IChatFrontDesk>(),
            new PlatformAdapters([_link.Adapter.Object], NullLogger<PlatformAdapters>.Instance),
            NullLogger<SlackMessageDispatcher>.Instance, _link.Offer(), _window.Object);

        await dispatcher.DispatchAsync(text, "U1", "C1", CancellationToken.None, Thread,
            AgentSmith.Server.Services.DispatcherDefaults.PlatformSlack, kind);
    }

    private const string Thread = "th-d153a";

    private void Handled() => _window.Verify(w => w.TryMessageAsync(
        It.Is<ChatThreadMessage>(m => m.Text == "what about the parser?"), It.IsAny<CancellationToken>()),
        Times.Once, "the message reaches the thread window as before");
}
