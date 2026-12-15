using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: talk reads the view route's JSON as the route writes it (web defaults, camelCase) — so a renamed
/// field of <see cref="SpecDialogView"/> fails here rather than leaving talk waiting on a reply it cannot see.
/// </summary>
public sealed class TalkViewReaderTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TalkViewReader_TheRoutesOwnJson_ReadsTranscriptDraftAndProjects()
    {
        var view = new TalkViewReader().Read(JsonSerializer.Serialize(Offered(), new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        view.Open.Should().BeTrue();
        view.Transcript.Should().Equal(new TalkTurn(false, "Add a dark mode"), new TalkTurn(true, "Here is a spec."));
        view.Computing.Should().BeFalse();
        view.Asked.Should().BeNull("an approval card is the draft, not a question the turn is blocked on");
        view.ProposalId.Should().Be("p-7");
        view.OpenQuestions.Should().Equal("Which tracker?");
        view.Projects.Should().Equal("alpha");
    }

    [Fact]
    public void TalkViewReader_AQuestionTheTurnIsBlockedOn_IsAsked()
    {
        var blocked = Offered() with { Question = Question("q1", QuestionType.FreeText, "Which theme?") };

        var view = new TalkViewReader().Read(JsonSerializer.Serialize(blocked, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        (view.Asked, view.ProposalId).Should().Be(("Which theme?", null));
    }

    // 2026-12-15-4d80a: A2A's CancelTask deletes by the session id, ListTasks orders by the last activity.
    [Fact]
    public void TalkViewReader_TheRoutesOwnJson_ReadsTheSessionIdAndLastActivity()
    {
        var view = new TalkViewReader().Read(JsonSerializer.Serialize(Offered(), new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        (view.SessionId, view.LastActivityAt).Should().Be(("s1", At));
    }

    // 2026-12-07-b471b: a Notice or Filing turn as the view route shows it — the shown transcript marks it, talk reads the mark.
    [Fact]
    public void TalkViewReader_AFrameworkLineOfTheShownTranscript_IsReadAsOne()
    {
        TranscriptTurn[] stored =
        [
            new(TranscriptRole.User, "Go", At),
            new(TranscriptRole.Assistant, "Still working on the previous turn.", At, SpecDialogTurnKind.Notice),
            new(TranscriptRole.Assistant, "Filed ALPHA-1.", At, SpecDialogTurnKind.Filing),
            new(TranscriptRole.Assistant, "A reply.", At, SpecDialogTurnKind.Answer),
        ];
        var shown = Offered() with { Session = Offered().Session! with { Transcript = AgentSmith.Server.Services.SpecDialog.SpecDialogShownTranscript.Turns(stored) } };

        var view = new TalkViewReader().Read(JsonSerializer.Serialize(shown, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        view.Transcript.Select(t => t.Framework).Should().Equal(false, true, true, false);
    }

    private static SpecDialogView Offered()
    {
        var proposal = new SpecDialogProposalPush("d-1", "spec", null, null, null, [], At)
        {
            ProposalId = "p-7", Questions = [new OpenQuestion("Which tracker?", "Jira", [])],
        };
        var session = new SpecDialogSessionView("s1", new SpecDialogProjectView("alpha", [], []),
            [new SpecDialogTurnView("user", "Add a dark mode", At, null), new SpecDialogTurnView("assistant", "Here is a spec.", At, null)],
            At, [], Proposal: proposal);
        return new SpecDialogView("d-1", session, [new SpecDialogProjectView("alpha", [], [])],
            Question("p-7", QuestionType.Approval, "Approve?"), SpecDialogTurnLivenessView.Idle);
    }

    private static SpecDialogChannelQuestion Question(string id, QuestionType type, string text) =>
        new("d-1", id, type.ToString().ToLowerInvariant(), text, [], At, null);
}
