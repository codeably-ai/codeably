using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Pocs.Chat;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-14-666cc: the turn carries the sketch the person accepted with Build it like this until the builder has
/// answered it.</summary>
public sealed class PocChatTurnRunnerSketchTests
{
    private static TranscriptTurn Said(TranscriptRole role, string text) => new(role, text, DateTimeOffset.UnixEpoch);

    private static TranscriptTurn Accepted(string key, int version) => new(TranscriptRole.User, $"Ratified mock v{version} of {key}.",
        DateTimeOffset.UnixEpoch, SpecDialogTurnKind.MockRatified, Mock: new MockRatificationTurn(key, version, "ann-person"));

    [Fact]
    public void AcceptedSketch_NewestAcceptanceNotYetAnswered_IsCarried()
    {
        var sketch = PocChatTurnRunner.AcceptedSketch([
            Said(TranscriptRole.User, "sketch the start page"), Accepted("start-page", 1), Said(TranscriptRole.Assistant, "v2 is up"),
            Accepted("start-page", 2), Said(TranscriptRole.User, "Build it like this: start-page v2")]);

        sketch.Should().Be(new PocBuildSketch("start-page", 2));
    }

    [Fact]
    public void AcceptedSketch_AnsweredAlready_OrNone_OrNotRightBeforeTheMessage_IsNull()
    {
        PocChatTurnRunner.AcceptedSketch([Accepted("start-page", 1), Said(TranscriptRole.User, "make the header blue"),
            Said(TranscriptRole.User, "and the footer")]).Should().BeNull("an acceptance whose own message never followed");
        PocChatTurnRunner.AcceptedSketch([Accepted("start-page", 1), Said(TranscriptRole.Assistant, "built"),
            Said(TranscriptRole.User, "make the header blue")]).Should().BeNull();
        PocChatTurnRunner.AcceptedSketch([Said(TranscriptRole.User, "a todo app")]).Should().BeNull();
    }
}
