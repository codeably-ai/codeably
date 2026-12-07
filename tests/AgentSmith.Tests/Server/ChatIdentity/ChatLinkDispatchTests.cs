using AgentSmith.Server.Models;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.SpecDialog.MidTurn;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: a direct message from an unlinked account carries the link and is then handled as before; a
/// channel message, or an installation that cannot link, sends no link.
/// </summary>
public sealed class ChatLinkDispatchTests : IDisposable
{
    private readonly ChatLinkRig _link = new();
    private readonly MidTurnRig _mid = new();
    private readonly ChatRunHarness _chat = new();

    public void Dispose()
    {
        _chat.Dispose();
        _mid.Dispose();
        _link.Dispose();
    }

    [Fact]
    public async Task SlackMessageDispatcher_UnlinkedUserInDirectMessage_GetsLinkAndIsHandled()
    {
        await DispatchAsync(isDirectMessage: true);

        _link.Sent.Should().ContainSingle().Which.Text.Should().Contain("/link-chat#link=");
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

    [Fact]
    public async Task SlackMessageDispatcher_ConfirmationCodeInDirectMessage_CompletesAndIsNotDispatched()
    {
        await _link.Offer().OfferInDirectMessageAsync(new ChatAccount("slack", "U1"), "C1", CancellationToken.None);
        var confirmed = await _link.Confirmation().ConfirmAsync(_link.Person("alice"), _link.LastCode()!, "alice", CancellationToken.None);
        _link.Sent.Clear();

        await DispatchAsync(isDirectMessage: true, confirmed.Link!.ConfirmationCode!);

        _link.Sent.Should().ContainSingle().Which.Text.Should().StartWith("Linked: this Slack account now acts as alice");
        (await _link.Principals().OfAsync("slack", "U1", CancellationToken.None)).State.Should().Be(ChatLinkState.Linked);
        _mid.Runner.Verify(r => r.RunTurnAsync(
            It.IsAny<ConversationState>(), It.IsAny<TurnPoster>(), It.IsAny<CancellationToken>()),
            Times.Never, "the code finishes the link and is no message for a conversation");
    }

    private async Task DispatchAsync(bool isDirectMessage, string text = "what about the parser?")
    {
        await _mid.OpenAsync();
        _mid.Turns();
        var dispatcher = new SlackMessageDispatcher(null!, null!, null!, null!, null!, null!, null!, null!, _mid.Router,
            _chat.Get<ChatRunAnswerRouter>(), new PlatformAdapters([_link.Adapter.Object], NullLogger<PlatformAdapters>.Instance),
            NullLogger<SlackMessageDispatcher>.Instance, _link.Offer());

        await dispatcher.DispatchAsync(text, "U1", "C1", CancellationToken.None, MidTurnRig.Thread,
            MidTurnRig.Platform, isDirectMessage: isDirectMessage);
    }

    private void Handled() => _mid.Runner.Verify(r => r.RunTurnAsync(
        It.IsAny<ConversationState>(), It.IsAny<TurnPoster>(), It.IsAny<CancellationToken>()),
        Times.Once, "the message reaches its conversation as before");
}
