using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>2026-12-11-470dc: a recorded turn folded into milestones — agents started, a conclusion, a verdict, draft
/// writes, a question; reads and searches counted as the dashboard counts them; the newest few and a count of the rest.</summary>
public sealed class TurnMilestoneReaderTests
{
    private readonly TurnMilestoneReader _reader = new();

    private static readonly TurnStep[] Turn =
    [
        new("thinking", "gpt", null, 1),
        new("tool", "read_file", "README.md", 2),
        new("tool", "spawn_agents", "2 agents", 3),
        new("tool", "explorer › read_file", "a.cs", 4),
        new("tool", "explorer › grep", "Login", 5),
        new("model", "explorer › gpt", "Found it.\n## Conclusion\nThe login lives in AuthService.\nMore.", 6),
        new("tool", "write_file", "spec.yaml", 7),
        new("tool", "reviewer › read_file", "spec.yaml", 8),
        new("model", "reviewer › gpt", "{\"verdict\":\"REFUSE\"}", 9),
        new("tool", "edit_file", "spec.yaml", 10),
        new("tool", "ask_human", "Which tracker?", 11),
    ];

    [Fact]
    public void Read_AWholeTurn_FoldsItIntoMilestones()
    {
        var done = _reader.Read(Turn, since: null);

        done.Lines.Should().Equal(
            "Draft file written: spec.yaml", "reviewer started", "reviewer review verdict: REFUSE",
            "Draft file edited: spec.yaml", "Asked the person: Which tracker?");
        done.Earlier.Should().Be(2, "explorer started and its conclusion are older than the newest five");
        done.Tally.Should().Be("3 reads · 1 search");
        done.Cursor.Should().Be(11);
    }

    [Fact]
    public void Read_AfterACursor_ListsOnlyWhatIsNew()
    {
        var done = _reader.Read(Turn, since: 9);

        done.Lines.Should().Equal("Draft file edited: spec.yaml", "Asked the person: Which tracker?");
        done.Tally.Should().BeNull();
        done.Cursor.Should().Be(11);
    }

    [Fact]
    public void Read_ACursorOfAnEarlierTurn_ReadsThisTurnWhole()
    {
        _reader.Read(Turn[..3], since: 40).Cursor.Should().Be(3);
        var none = _reader.Read([], since: 7);
        (none.IsEmpty, none.Cursor).Should().Be((true, 7));
    }
}
