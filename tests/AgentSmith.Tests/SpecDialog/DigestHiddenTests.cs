using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Runs;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets.Conversation;
using AgentSmith.Tests.Tickets;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-17-b7c1: a digest is the model's memory of older turns, never a turn a person reads; an answer is what
/// the model said, never the captions of the tool images its loop was shown.</summary>
public sealed class DigestHiddenTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.UnixEpoch;

    private static readonly TranscriptTurn[] Transcript =
    [
        new(TranscriptRole.User, "a dark mode", At),
        new(TranscriptRole.Assistant, "here it is\n```yaml\nspec: x\n```", At.AddMinutes(1)),
        new(TranscriptRole.Assistant, "**Digest of turns 1 to 2**", At.AddMinutes(2), SpecDialogTurnKind.Digest,
            Author: SpecDialogDigestInstruction.Author, DigestThrough: 1),
        new(TranscriptRole.User, "thanks", At.AddMinutes(3)),
    ];

    [Fact]
    public void ShownTranscript_LeavesDigestsOut()
    {
        SpecDialogShownTranscript.Turns(Transcript).Select(turn => turn.Text)
            .Should().NotContain(text => text.Contains("Digest"))
            .And.HaveCount(3);
    }

    [Fact]
    public void CardTurn_IndexesTheShownTurns()
    {
        var transcript = new[] { Transcript[2], Transcript[0], Transcript[1], Transcript[3] };

        SpecDialogShownTranscript.CardTurn(transcript).Should().Be(1);
        SpecDialogShownTranscript.Shown(transcript)[1].Text.Should().StartWith("here it is");
    }

    [Fact]
    public void TicketTranscript_LeavesDigestsOut_AndKeepsStoredIndexes()
    {
        var reader = new TicketTranscriptReader(Mock.Of<IServiceScopeFactory>(), NullLogger<TicketTranscriptReader>.Instance);
        var session = TicketConversationFixtures.Session(Transcript);

        var entries = reader.Turns(session).ToList();

        entries.Should().HaveCount(3);
        entries[^1].Id.Should().EndWith(":3");
    }

    [Fact]
    public void AnswerText_IsTheAssistantsText_NotTheImageCaptions()
    {
        var response = new ChatResponse(
        [
            new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call-1", "write_mock")]),
            new ChatMessage(ChatRole.Tool, [new FunctionResultContent("call-1", "written")]),
            new ChatMessage(ChatRole.User, [new TextContent("[image from write_mock, call call-1: desktop screenshot]")]),
            new ChatMessage(ChatRole.Assistant, "I made a dark mode mock."),
        ]);

        response.AnswerText().Should().Be("I made a dark mode mock.");
        response.Text.Should().Contain("[image from write_mock");
    }
}
