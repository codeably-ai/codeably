using System.Text.Json.Nodes;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: which chat message reaches the front desk — a mention or a direct message outside a thread that
/// shows a conversation, once each; a plain channel message never does.
/// </summary>
public sealed class FrontDeskDispatchTests
{
    private readonly Mock<IChatThreadWindow> _window = new();
    private readonly Mock<IChatFrontDesk> _desk = new();
    private readonly RecordingThreadAdapter _threads = new("slack");

    [Fact]
    public async Task SlackMessageDispatcher_UnlinkedThreadMessage_ReachesFrontDesk()
    {
        await DispatchAsync(ChatEventKind.Mention, linked: false);

        _desk.Verify(d => d.TakeAsync(It.Is<ChatThreadMessage>(m => m.Text == "what's open?" && m.ThreadId == "T1"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SlackMessageDispatcher_LinkedThreadMessage_SkipsFrontDesk()
    {
        await DispatchAsync(ChatEventKind.Mention, linked: true);

        _desk.VerifyNoOtherCalls();
    }

    // 2026-12-06-d153e: no run takes a thread's text as its answer any more — a linked thread's message is the
    // conversation's, whatever a bound run asks.
    [Fact]
    public async Task SlackMessageDispatcher_FreeTextInLinkedThread_GoesToConversation()
    {
        await DispatchAsync(ChatEventKind.ChannelMessage, linked: true);

        _window.Verify(w => w.TryMessageAsync(It.Is<ChatThreadMessage>(m => m.Text == "what's open?" && m.ThreadId == "T1"),
            It.IsAny<CancellationToken>()), Times.Once);
        _desk.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SlackMessageDispatcher_PlainChannelMessage_StartsNoTurn()
    {
        await DispatchAsync(ChatEventKind.ChannelMessage, linked: false);

        _desk.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SlackMessageDispatcher_Mention_StartsOneTurn()
    {
        var mention = Event("app_mention");
        var copy = Event("message");

        SlackPayloadExtractor.KindOf(mention).Should().Be(ChatEventKind.Mention);
        SlackPayloadExtractor.IsMentionCopy(copy).Should().BeTrue("Slack delivers the mention a second time as a message");
        SlackPayloadExtractor.IsMentionCopy(mention).Should().BeFalse();
        await DispatchAsync(SlackPayloadExtractor.KindOf(mention), linked: false);

        _desk.Verify(d => d.TakeAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void SlackPayloadExtractor_DirectMessage_IsItsOwnKind() =>
        SlackPayloadExtractor.KindOf(JsonNode.Parse("""{"event":{"type":"message","channel_type":"im","text":"hi"}}""")!)
            .Should().Be(ChatEventKind.DirectMessage);

    // 2026-12-07-dce3b: the error goes to its writer, the thread gets only the pointer, the channel's top level nothing.
    [Fact]
    public async Task SlackMessageDispatcher_ErrorInAChannelThread_GoesToTheWriterInThatThread()
    {
        _desk.Setup(d => d.TakeAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        await DispatchAsync(ChatEventKind.Mention, linked: false);

        var sent = _threads.Private.Should().ContainSingle().Subject;
        (sent.Thread.ChannelId, sent.Thread.ThreadId, sent.To.Account.ChatUserId, sent.Text).Should().Be(("C1", "T1", "U1", ":x: boom"));
        _threads.Posts.Should().ContainSingle().Which.Text.Should().StartWith("Something went wrong with your message");
    }

    // 2026-12-08-c513a: a message whose handling threw is answered by the error, so its busy sign comes off.
    [Fact]
    public async Task SlackMessageDispatcher_HandlingThrows_TakesTheBusySignOff()
    {
        var marks = new InMemoryChatBusyMarks();
        var adapters = new ChatThreadAdapters([_threads], NullLogger<ChatThreadAdapters>.Instance);
        var busy = new AgentSmith.Server.Services.ChatThreads.ChatBusy(marks, adapters, TimeProvider.System,
            NullLogger<AgentSmith.Server.Services.ChatThreads.ChatBusy>.Instance);
        _window.Setup(w => w.TryMessageAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _desk.Setup(d => d.TakeAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>()))
            .Returns(async (ChatThreadMessage m, CancellationToken ct) =>
            {
                await busy.MarkAsync(new ChatThread(m.Platform, m.ChannelId, m.ThreadId, m.UserId), m.MessageId, ct);
                throw new InvalidOperationException("the turn broke");
            });
        var dispatcher = new SlackMessageDispatcher(_desk.Object, adapters, NullLogger<SlackMessageDispatcher>.Instance,
            Mock.Of<IChatLinkOffer>(), _window.Object, busy);

        await dispatcher.DispatchAsync("hi", "U1", "D1", CancellationToken.None, "D1", DispatcherDefaults.PlatformSlack,
            ChatEventKind.DirectMessage, messageId: "1700.10");

        _threads.Busy.Should().Equal(("show", "1700.10"), ("clear", "1700.10"));
        marks.Marks.Should().BeEmpty();
    }

    // 2026-12-14-666ce: a direct message holding a key gets the guard's sentence; neither the front desk nor a conversation sees it.
    [Fact]
    public async Task SlackMessageDispatcher_ADirectMessageWithAKey_GetsTheSentence_AndGoesNoFurther()
    {
        var dispatcher = new SlackMessageDispatcher(_desk.Object,
            new ChatThreadAdapters([_threads], NullLogger<ChatThreadAdapters>.Instance), NullLogger<SlackMessageDispatcher>.Instance,
            Mock.Of<IChatLinkOffer>(), _window.Object,
            secrets: new AgentSmith.Application.Services.Secrets.MessageSecretGuard(new AgentSmith.Application.Services.Secrets.SecretShapeList()));

        await dispatcher.DispatchAsync("key AKIAIOSFODNN7EXAMPLE", "U1", "D1", CancellationToken.None, "D1", DispatcherDefaults.PlatformSlack,
            ChatEventKind.DirectMessage);

        _threads.Posts.Should().ContainSingle().Which.Text.Should().Contain("an AWS access key id").And.NotContain("AKIAIOSFODNN7EXAMPLE");
        _desk.VerifyNoOtherCalls();
    }

    // A plain channel message outside a linked thread was never going anywhere, so it is not answered for a key either.
    [Fact]
    public async Task SlackMessageDispatcher_APlainChannelMessageWithAKey_IsNotAnswered()
    {
        _window.Setup(w => w.TryMessageAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var dispatcher = new SlackMessageDispatcher(_desk.Object,
            new ChatThreadAdapters([_threads], NullLogger<ChatThreadAdapters>.Instance), NullLogger<SlackMessageDispatcher>.Instance,
            Mock.Of<IChatLinkOffer>(), _window.Object,
            secrets: new AgentSmith.Application.Services.Secrets.MessageSecretGuard(new AgentSmith.Application.Services.Secrets.SecretShapeList()));

        await dispatcher.DispatchAsync("key AKIAIOSFODNN7EXAMPLE", "U1", "C1", CancellationToken.None, "T1", DispatcherDefaults.PlatformSlack,
            ChatEventKind.ChannelMessage);

        _threads.Posts.Should().BeEmpty();
        _threads.Private.Should().BeEmpty();
        _desk.VerifyNoOtherCalls();
    }

    private async Task DispatchAsync(ChatEventKind kind, bool linked)
    {
        _window.Setup(w => w.TryMessageAsync(It.IsAny<ChatThreadMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(linked);
        var dispatcher = new SlackMessageDispatcher(_desk.Object,
            new ChatThreadAdapters([_threads], NullLogger<ChatThreadAdapters>.Instance), NullLogger<SlackMessageDispatcher>.Instance,
            Mock.Of<IChatLinkOffer>(), _window.Object);

        await dispatcher.DispatchAsync("what's open?", "U1", "C1", CancellationToken.None, "T1", DispatcherDefaults.PlatformSlack, kind);
    }

    private static JsonNode Event(string type) => JsonNode.Parse($$$"""
        {"authorizations": [{"user_id": "UBOT"}],
         "event": {"type": "{{{type}}}", "user": "U1", "text": "<@UBOT> what's open?", "channel": "C1", "channel_type": "channel", "ts": "1.1"}}
        """)!;
}
