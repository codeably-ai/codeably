using AgentSmith.Application.Services;
using AgentSmith.Application.Services.SpecDialog.Surface;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using FluentAssertions;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>
/// 2026-12-07-023da: where a design turn writes its reply, an agent's turn is told the reply is what its counterpart
/// reads, in the language its counterpart writes in as its last message shows, and names the conversation in it; a person's turn keeps its lines.
/// </summary>
public sealed class ReplySurfaceLinesTests
{
    private const string ChatThread = "verbatim to the chat thread";
    private const string LastMessageLanguage =
        "in the language your counterpart writes in, as the text of its last message shows";

    [Fact]
    public void Reply_Person_IsTheLineEveryTurnCarriedBefore() =>
        ReplySurfaceLines.Reply(TurnSurface.Person)
            .Should().Be("Write the reply text now — it is delivered verbatim to the chat thread.");

    [Fact]
    public void Reply_Agent_NamesTheLastMessagesLanguageAndNoChatThread() =>
        ReplySurfaceLines.Reply(TurnSurface.Agent)
            .Should().Contain("it is what your counterpart reads")
            .And.Contain("Write it " + LastMessageLanguage)
            .And.Contain("whatever its poster's name suggests")
            .And.NotContain(ChatThread);

    [Fact]
    public void NameNote_Person_IsTheLineEveryTurnCarriedBefore() =>
        ReplySurfaceLines.NameNote(TurnSurface.Person).Should().Be(
            "This conversation has no name yet. Before writing the reply, call name_conversation once, in the language "
            + "of this reply. It is not a source read: call it even when the answer needs no tool.");

    [Fact]
    public void NameNote_Agent_NamesInTheLastMessagesLanguage() =>
        ReplySurfaceLines.NameNote(TurnSurface.Agent)
            .Should().Contain("call name_conversation once, " + LastMessageLanguage);

    [Fact]
    public void Build_AgentSurface_CarriesTheAgentLinesInTheReplySection()
    {
        var prompt = Prompt(TurnSurface.Agent);

        prompt.Should().NotContain(ChatThread);
        var reply = prompt[prompt.IndexOf("## Your reply", StringComparison.Ordinal)..];
        reply.Should().Contain(ReplySurfaceLines.AgentReply).And.Contain(ReplySurfaceLines.AgentNameNote);
    }

    [Fact]
    public void Build_PersonSurface_EqualsATurnThatCarriesNoSurface()
    {
        var person = Prompt(TurnSurface.Person);

        person.Should().Be(Prompt(surface: null))
            .And.Contain(ReplySurfaceLines.PersonReply).And.Contain(ReplySurfaceLines.PersonNameNote);
    }

    private static string Prompt(TurnSurface? surface)
    {
        var pipeline = new PipelineContext();
        pipeline.Set<IReadOnlyList<SpecDialogTurn>>(ContextKeys.SpecDialogTranscript,
            [new SpecDialogTurn("user", "What does the background worker do?")]);
        pipeline.Set(ContextKeys.SpecDialogNameable, true);
        if (surface is { } seeded) pipeline.Set(ContextKeys.TurnSurface, seeded);
        return new SpecDialogPromptFactory().Build(pipeline, 0, 0);
    }
}
