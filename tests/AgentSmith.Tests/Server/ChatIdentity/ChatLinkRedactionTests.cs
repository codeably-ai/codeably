using AgentSmith.Server.Extensions;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>2026-12-06-d153a: a logged Slack body never carries a link code.</summary>
public sealed class ChatLinkRedactionTests
{
    [Fact]
    public void WithoutChatLinkCodes_SlackBodyCarryingTheLink_KeepsTheAddressNotTheCode()
    {
        const string body = """{"event":{"bot_id":"B1","text":"Link it: https://codeably.example/link-chat?link=abc-DEF_123%3D\nThe link works once"}}""";

        body.WithoutChatLinkCodes().Should().Contain("link-chat?link=…").And.NotContain("abc-DEF_123");
    }
}
