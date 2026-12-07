using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.Dispatcher;

public sealed class SpecCommandParserTests
{
    private readonly SpecCommandParser _parser = new();

    [Fact]
    public void Parse_BareSpec_ReturnsOpenWithoutProject() =>
        _parser.Parse("/spec").Should().Be(new SpecOpenCommand(Project: null));

    [Fact]
    public void Parse_SpecWithProject_ReturnsOpenWithProject() =>
        _parser.Parse("/spec backend").Should().Be(new SpecOpenCommand("backend"));

    /// <summary>
    /// 2026-09-22-2a86: the three spellings only this parser ever built. They are not
    /// keywords any more — each is read as the project it names, which is answered with
    /// "unknown project" by the scope resolver rather than silently doing something else.
    /// </summary>
    [Theory]
    [InlineData("/spec list", "list")]
    [InlineData("/spec resume abc123", "resume")]
    [InlineData("/spec resume", "resume")]
    [InlineData("/spec new", "new")]
    public void Parse_TheListResumeAndForkSpellings_AreNoLongerParsed(string text, string project) =>
        _parser.Parse(text).Should().BeOfType<SpecOpenCommand>().Which.Project.Should().Be(project);

    /// <summary>2026-12-06-d153b: the word after the project names a ticket to work on.</summary>
    [Fact]
    public void Parse_AProjectAndATicket_CarriesBoth() =>
        _parser.Parse("/spec shop 4711").Should().Be(new SpecOpenCommand("shop", TicketId: "4711"));

    /// <summary>2026-12-07-a771d: a word that is not shaped like a ticket starts the first message, never a ticket.</summary>
    [Fact]
    public void Parse_SecondWordNotATicket_StartsTheText() =>
        _parser.Parse("/spec new backend").Should().Be(new SpecOpenCommand("new", Text: "backend"));

    [Fact]
    public void Parse_ProjectTicketAndText_CarriesAllThree() =>
        _parser.Parse("/spec shop #4711 the login fails")
            .Should().Be(new SpecOpenCommand("shop", TicketId: "#4711", Text: "the login fails"));

    [Fact]
    public void Parse_JiraKey_IsATicket() =>
        _parser.Parse("/spec shop ABC-12").Should().Be(new SpecOpenCommand("shop", TicketId: "ABC-12"));

    [Theory]
    [InlineData("/spec shop\nthe login fails\nafter a reset", null, "the login fails\nafter a reset")]
    [InlineData("/spec shop 12\nthe login fails\n\nafter a reset", "12", "the login fails\n\nafter a reset")]
    [InlineData("/spec shop\t12  the login   fails ", "12", "the login   fails")]
    public void Parse_NewlineAfterProjectOrTicket_SplitsThereAndKeepsTheText(string text, string? ticket, string rest) =>
        _parser.Parse(text).Should().Be(new SpecOpenCommand("shop", TicketId: ticket, Text: rest));

    [Theory]
    [InlineData("/spec shop 12abc", "12abc")]
    [InlineData("/spec shop ABC-", "ABC-")]
    [InlineData("/spec shop #", "#")]
    public void Parse_WordAlmostATicket_IsText(string text, string rest) =>
        _parser.Parse(text).Should().Be(new SpecOpenCommand("shop", Text: rest));

    /// <summary>The door chat still has, unchanged — including the case it is typed in.</summary>
    [Fact]
    public void Parse_TheOpeningSpelling_IsUnchangedForChat()
    {
        _parser.Parse("/SPEC").Should().Be(new SpecOpenCommand(Project: null));
        _parser.Parse("/SPEC Backend").Should().Be(new SpecOpenCommand("Backend"));
        _parser.Parse("  /spec backend  ").Should().Be(new SpecOpenCommand("backend"));
    }

    [Theory]
    [InlineData("fix #42 in sample")]
    [InlineData("spec without slash")]
    [InlineData("/specification")]
    [InlineData("hello")]
    public void Parse_NonSpecText_ReturnsNull(string text) =>
        _parser.Parse(text).Should().BeNull();
}
