using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Services.Bus;
using AgentSmith.Infrastructure.Services.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Server;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>
/// A conversation's question stream outlives every turn, so a turn relays only what is asked
/// after it started. The REAL bus and the REAL dialogue transport over one in-memory stream.
/// </summary>
public sealed class SpecDialogQuestionPumpTests
{
    private const string Session = "s-1";

    private readonly FakeRedisStreams _redis = new();
    private readonly RecordingDialogHub _hub = new();
    private readonly SpecDialogPendingQuestions _pending =
        new(new SpecDialogTurnGate(TimeProvider.System));
    private readonly RedisDialogueTransport _transport;
    private readonly SpecDialogQuestionPump _pump;

    public SpecDialogQuestionPumpTests()
    {
        _transport = new RedisDialogueTransport(_redis.Connection, NullLogger<RedisDialogueTransport>.Instance);
        var messenger = new SpecDialogMessenger(
            [new DashboardAdapter(NullLogger<DashboardAdapter>.Instance, _hub)],
            NullLogger<SpecDialogMessenger>.Instance);
        _pump = new SpecDialogQuestionPump(
            new RedisMessageBus(_redis.Connection, NullLogger<RedisMessageBus>.Instance),
            messenger, _pending, new SpecDialogReplyComposer(), NullLogger<SpecDialogQuestionPump>.Instance);
    }

    [Fact]
    public async Task StartAsync_EarlierTurnsQuestionOnTheStream_IsNotRelayed()
    {
        await AskAsync("q-old", "Which repo did you mean?");
        using var stop = new CancellationTokenSource();

        var pumping = await _pump.StartAsync(State(), stop.Token);
        await AskAsync("q-new", "Should the cache expire?");
        await TestWaits.UntilAsync(() => Posted().Any(), "the new question is relayed");
        await stop.CancelAsync();
        await pumping;

        Posted().Should().ContainSingle().Which.Should().Contain("Should the cache expire?",
            "the earlier turn's question was answered there and is not asked again");
        _pending.TryPeek(Session, out var pending).Should().BeTrue();
        pending.Question.QuestionId.Should().Be("q-new");
    }

    [Fact]
    public async Task StartAsync_QuestionPublishedAfterStart_IsRelayedAndPending()
    {
        using var stop = new CancellationTokenSource();

        var pumping = await _pump.StartAsync(State(), stop.Token);
        await AskAsync("q-1", "Keep the old endpoint?");
        await TestWaits.UntilAsync(() => _pending.TryPeek(Session, out _), "the question is set pending");
        await TestWaits.UntilAsync(() => Posted().Any(), "the question is posted");
        await stop.CancelAsync();
        await pumping;

        Posted().Single().Should().Contain("Keep the old endpoint?");
        _pending.TryPeek(Session, out var pending).Should().BeTrue();
        pending.Question.QuestionId.Should().Be("q-1");
    }

    // 2026-12-07-77d3d: a design turn's batch reaches Work it out with its choices, as the card's push and in the store
    // a reloaded page reads; the line above it is posted as the agent's own sentence.
    [Fact]
    public async Task StartAsync_BatchOnTheDashboard_ChoicesAndBatchReachTheStoreAndTheHubEvent()
    {
        using var stop = new CancellationTokenSource();

        var pumping = await _pump.StartAsync(State(), stop.Token);
        await _transport.PublishQuestionAsync(Session, BatchOfTwo("q-b"), CancellationToken.None);
        await TestWaits.UntilAsync(() => Pushed().Any(), "the typed question is pushed");
        await stop.CancelAsync();
        await pumping;

        _pending.TryPeek(Session, out var pending).Should().BeTrue();
        pending.Question.Batch.Should().HaveCount(2);
        pending.Question.Batch![0].Choices.Should().Equal(new DialogChoice("Database", "Its own schema"), new DialogChoice("Browser"));
        var card = Pushed().Single();
        card.Kind.Should().Be("choice");
        card.Text.Should().Be("Two things first.");
        card.Batch![0].RecommendedIndex.Should().Be(0);
        card.Batch[1].Choices.Should().BeNull("a question without choices stays a text answer");
        Posted().Should().ContainSingle().Which.Should().Be("Two things first.");
    }

    // 2026-12-06-d153b: a chat thread is a window onto the dashboard's conversation; it reads the batch as numbered
    // text, the line once, while the page gets the line and the card.
    [Fact]
    public async Task StartAsync_BatchMirroredIntoAChatThread_IsNumberedText()
    {
        var mirrored = new List<string>();
        var mirror = new Mock<IChatThreadMirror>();
        mirror.Setup(m => m.TextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, CancellationToken>((_, text, _) => mirrored.Add(text))
            .Returns(Task.CompletedTask);
        var pump = new SpecDialogQuestionPump(
            new RedisMessageBus(_redis.Connection, NullLogger<RedisMessageBus>.Instance),
            new SpecDialogMessenger(
                [new DashboardAdapter(NullLogger<DashboardAdapter>.Instance, _hub)],
                NullLogger<SpecDialogMessenger>.Instance, mirror.Object),
            _pending, new SpecDialogReplyComposer(), NullLogger<SpecDialogQuestionPump>.Instance);
        using var stop = new CancellationTokenSource();

        var pumping = await pump.StartAsync(State(), stop.Token);
        await _transport.PublishQuestionAsync(Session, BatchOfTwo("q-s"), CancellationToken.None);
        await TestWaits.UntilAsync(() => Pushed().Any(), "the typed question is pushed");
        await stop.CancelAsync();
        await pumping;

        mirrored.Should().ContainSingle().Which.Should().Contain("1. Where does it keep its data?")
            .And.Contain("Database — Its own schema (recommended)").And.Contain("2. Anything else?");
        Posted().Should().ContainSingle().Which.Should().Be("Two things first.");
    }

    // The design turn's own ask_human through the real transport and bus: one batch of two, one answer back.
    [Fact]
    public async Task AskHuman_BatchOfTwo_ShowsOneCardAndContinuesWithBothAnswers()
    {
        using var stop = new CancellationTokenSource();
        var pumping = await _pump.StartAsync(State(), stop.Token);
        var host = new HumanToolHost(_transport, Session);

        var asking = host.AskHuman("Two things first.", questions:
        [
            new("Where does it keep its data?", [new("Database", "Its own schema"), new("Browser")], 0),
            new("Anything else?"),
        ]);
        await TestWaits.UntilAsync(() => Pushed().Any(), "the card is pushed");
        var card = Pushed().Single();
        await _transport.PublishAnswerAsync(Session,
            new DialogAnswer(card.QuestionId, "Where does it keep its data? Database\nAnything else? No", null, DateTimeOffset.UtcNow, "U1"),
            CancellationToken.None);

        (await asking).Should().Be("Answer: Where does it keep its data? Database\nAnything else? No");
        await stop.CancelAsync();
        await pumping;
    }

    private static DialogQuestion BatchOfTwo(string id) =>
        new(id, QuestionType.Choice, "Two things first.", null, null, null, TimeSpan.Zero)
        {
            Batch =
            [
                new("Where does it keep its data?", [new("Database", "Its own schema"), new("Browser")], 0),
                new("Anything else?"),
            ],
        };

    private IEnumerable<SpecDialogChannelQuestion> Pushed() =>
        _hub.Pushes.Where(push => push.Method == "SpecDialogQuestion").SelectMany(push => push.Args.OfType<SpecDialogChannelQuestion>());

    private Task AskAsync(string id, string text) =>
        _transport.PublishQuestionAsync(Session,
            new DialogQuestion(id, QuestionType.FreeText, text, null, null, null, TimeSpan.Zero),
            CancellationToken.None);

    private IEnumerable<string> Posted() =>
        _hub.Pushes.SelectMany(push => push.Args.OfType<SpecDialogChannelMessage>()).Select(m => m.Text);

    private static ConversationState State() => new()
    {
        JobId = Session, ChannelId = "d-1", ThreadId = "d-1", UserId = "U1", Platform = "dashboard",
        Project = "sample", TicketId = string.Empty, StartedAt = DateTimeOffset.UtcNow,
    };
}
