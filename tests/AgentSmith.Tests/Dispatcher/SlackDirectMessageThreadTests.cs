using System.Text.Json.Nodes;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services.Adapters;
using FluentAssertions;

namespace AgentSmith.Tests.Dispatcher;

/// <summary>
/// 2026-12-06-d153b: a Slack direct message is one thread keyed by its channel, so every top-level message in it reaches
/// the same conversation, and the answer is posted at the top level rather than under the first message.
/// </summary>
public sealed class SlackDirectMessageThreadTests
{
    [Fact]
    public void SlackDirectMessage_TwoTopLevelMessages_SameThreadKey()
    {
        var first = SlackPayloadExtractor.ExtractEventFields(Event("im", "1700000000.000100"));
        var second = SlackPayloadExtractor.ExtractEventFields(Event("im", "1700000042.000200"));

        first.threadId.Should().Be("D42");
        second.threadId.Should().Be(first.threadId);
    }

    [Fact]
    public void SlackChannelMessage_TopLevel_IsItsOwnThread() =>
        SlackPayloadExtractor.ExtractEventFields(Event("channel", "1700000000.000100")).threadId
            .Should().Be("1700000000.000100");

    [Fact]
    public void ThreadOf_TheChannelItself_PostsAtTheTopLevel()
    {
        SlackTimestamp.ThreadOf("D42", "D42").Should().BeNull();
        SlackTimestamp.ThreadOf("C1", "1700000000.000100").Should().Be("1700000000.000100");
    }

    private static JsonNode Event(string channelType, string ts) => JsonNode.Parse($$$"""
        {"event": {"type": "message", "user": "U1", "text": "hello", "channel": "D42", "channel_type": "{{{channelType}}}", "ts": "{{{ts}}}"}}
        """)!;
}
