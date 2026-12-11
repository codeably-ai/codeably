using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-11-470dc: read_conversation's since_seq and include over the view route.</summary>
public sealed class SpecDialogViewSliceTests
{
    private readonly SpecDialogViewSlice _slice = new();

    [Fact]
    public void Slice_WithoutACursor_IsTheWholeView()
    {
        var view = View();
        _slice.Slice(view, null, null).Should().BeSameAs(view);
    }

    [Fact]
    public void Slice_SinceSeq_KeepsNewerStepsAndDropsProjectsAndTranscriptUnlessIncluded()
    {
        var sliced = _slice.Slice(View(), 1, null);

        sliced.Turn.Steps.Select(s => s.Seq).Should().Equal(2, 3);
        sliced.Projects.Should().BeEmpty();
        sliced.Session!.Transcript.Should().BeEmpty();

        var included = _slice.Slice(View(), 2, "projects, transcript");
        included.Turn.Steps.Select(s => s.Seq).Should().Equal(3);
        included.Projects.Should().ContainSingle();
        included.Session!.Transcript.Should().ContainSingle();
    }

    private static SpecDialogView View()
    {
        var at = DateTimeOffset.UnixEpoch;
        var steps = Enumerable.Range(1, 3).Select(seq => new SpecDialogActivityPush("d-1", "tool", "read_file", null, at, seq, at)).ToList();
        var project = new SpecDialogProjectView("alpha", [], []);
        var session = new SpecDialogSessionView("s-1", project, [new SpecDialogTurnView("user", "hi", at, null)], at, []);
        return new SpecDialogView("d-1", session, [project], null, new SpecDialogTurnLivenessView(true, 5, steps, at));
    }
}
