using System.Text.Json;
using AgentSmith.Infrastructure.Services.Workers;
using FluentAssertions;

namespace AgentSmith.Tests.Workers;

/// <summary>2026-12-11-3e9a: the Claude CLI asked for tools in its native markup and the parser took the request for
/// the master's final answer. The reply below is the shape it wrote (paths neutralised).</summary>
public sealed class WorkerInvokeMarkupTests
{
    private const string NativeMarkup =
        """
        <invoke name="grep_in_tree">
        <parameter name="pattern">AuthorizationService</parameter>
        <parameter name="root">source/Sample.API</parameter>
        <parameter name="glob">*.cs</parameter>
        <parameter name="head_limit">40</parameter>
        </invoke>
        <invoke name="read_file">
        <parameter name="path">source/Sample.API/Program.cs</parameter>
        </invoke>
        """;

    private readonly WorkerReplyParser _parser = new(new WorkerJsonFormat());

    [Fact]
    public void NativeMarkup_IsReadAsToolCalls()
    {
        _parser.TryParse(NativeMarkup, out var reply, out var problem).Should().BeTrue();

        problem.Should().BeNull();
        reply.Text.Should().BeNull();
        reply.ToolCalls!.Select(c => c.Name).Should().Equal("grep_in_tree", "read_file");
        var grep = reply.ToolCalls![0].Arguments;
        grep.GetProperty("root").GetString().Should().Be("source/Sample.API");
        grep.GetProperty("head_limit").ValueKind.Should().Be(JsonValueKind.Number);
        reply.ToolCalls![1].Arguments.GetProperty("path").GetString().Should().Be("source/Sample.API/Program.cs");
    }

    [Fact]
    public void NativeMarkup_JsonValue_IsTakenAsJson_TextStaysText()
    {
        const string markup = """
            <invoke name="edit"><parameter name="edits">[{"old_string":"a","new_string":"b"}]</parameter><parameter name="note">-- not json</parameter></invoke>
            """;

        _parser.TryParse(markup, out var reply, out _).Should().BeTrue();

        reply.ToolCalls![0].Arguments.GetProperty("edits").ValueKind.Should().Be(JsonValueKind.Array);
        reply.ToolCalls![0].Arguments.GetProperty("note").GetString().Should().Be("-- not json");
    }

    [Fact]
    public void Prose_WithoutMarkup_StaysTheAnswer()
    {
        _parser.TryParse("Nothing exploitable in the read paths.", out var reply, out _).Should().BeTrue();

        reply.ToolCalls.Should().BeNull();
        reply.Text.Should().Be("Nothing exploitable in the read paths.");
    }
}
