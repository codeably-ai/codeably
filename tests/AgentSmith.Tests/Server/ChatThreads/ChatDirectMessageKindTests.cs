using System.Text.Json.Nodes;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-07-a771a: the admin conversation opens only in a direct message, so a group conversation must never count
/// as one — Slack's multi-person DM (channel_type mpim) and a Teams group chat (conversationType groupChat).
/// </summary>
public sealed class ChatDirectMessageKindTests
{
    [Theory]
    [InlineData("im", true)]
    [InlineData("mpim", false)]
    [InlineData("channel", false)]
    [InlineData("group", false)]
    public void SlackPayloadExtractor_ChannelType_IsDirectOnlyForIm(string channelType, bool direct)
    {
        var payload = JsonNode.Parse($$$"""{"event":{"type":"message","channel_type":"{{{channelType}}}"}}""")!;

        SlackPayloadExtractor.IsDirectMessage(payload).Should().Be(direct);
        (SlackPayloadExtractor.KindOf(payload) == ChatEventKind.DirectMessage).Should().Be(direct);
    }

    [Theory]
    [InlineData("personal", ChatEventKind.DirectMessage)]
    [InlineData("groupChat", ChatEventKind.Mention)]
    [InlineData("channel", ChatEventKind.Mention)]
    public void TeamsActivitySender_ConversationType_IsDirectOnlyForPersonal(string type, ChatEventKind kind)
    {
        var activity = JsonNode.Parse($$$"""{"conversation":{"conversationType":"{{{type}}}"}}""")!;

        TeamsActivitySender.KindOf(activity).Should().Be(kind);
    }
}
