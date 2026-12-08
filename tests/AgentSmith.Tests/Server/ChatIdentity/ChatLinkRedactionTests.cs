using AgentSmith.Server.Extensions;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>2026-12-06-d153a: a logged Slack body never carries a link code. 2026-12-07-8c7f: nor the six-digit code
/// that finishes a link.</summary>
public sealed class ChatLinkRedactionTests
{
    [Fact]
    public void WithoutChatLinkCodes_SlackBodyCarryingTheLink_KeepsTheAddressNotTheCode()
    {
        const string body = """{"event":{"bot_id":"B1","text":"Link it: https://codeably.example/link-chat#link=abc-DEF_123%3D\nThe link works once"}}""";

        body.WithoutChatLinkCodes().Should().Contain("link-chat#link=…").And.NotContain("abc-DEF_123");
    }

    [Theory]
    [InlineData("""{"event":{"channel_type":"im","text":"482 913","blocks":[{"elements":[{"type":"text","text":"482 913"}]}]}}""")]
    [InlineData("""{"event":{"text":"<tel:482913|482913>"}}""")]
    [InlineData("482913")]
    public void ChatLinkRedaction_SixDigitCode_IsRedacted(string logged) =>
        logged.WithoutChatLinkCodes().Should().NotContain("482").And.NotContain("913");

    [Fact]
    public void ChatLinkRedaction_NumbersInsideText_AreKept() =>
        """{"event":{"ts":"1733580000.123456","text":"ticket 123456 is done"}}""".WithoutChatLinkCodes()
            .Should().Contain("1733580000.123456").And.Contain("ticket 123456 is done");
}
