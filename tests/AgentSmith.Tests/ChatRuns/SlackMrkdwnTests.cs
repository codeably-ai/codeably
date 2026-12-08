using AgentSmith.Server.Services.ChatThreads;
using FluentAssertions;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>2026-12-08-c513b: the model's CommonMark in the shapes Slack renders.</summary>
public sealed class SlackMrkdwnTests
{
    [Fact]
    public void SlackMrkdwn_Bold_ItalicStrikeHeadingBullet()
    {
        var text = "## Plan **now**\n**bold** and __bold__, *italic* and _italic_, ~~gone~~\n* first\n  * nested\n- dash stays";

        SlackMrkdwn.FromCommonMark(text).Should().Be(
            "*Plan now*\n*bold* and *bold*, _italic_ and _italic_, ~gone~\n• first\n  • nested\n- dash stays");
    }

    [Fact]
    public void SlackMrkdwn_Link_HttpsConverted_JavascriptOrPipeUrlKept()
    {
        SlackMrkdwn.FromCommonMark("see [the **PR**](https://example.com/pr/1?a=b_c) or [mail](mailto:a@example.com)")
            .Should().Be("see <https://example.com/pr/1?a=b_c|the *PR*> or <mailto:a@example.com|mail>");
        SlackMrkdwn.FromCommonMark("[x](javascript:alert(1)) [y](https://e.com/a|b) [<!here>](https://e.com)")
            .Should().Be("[x](javascript:alert(1)) [y](https://e.com/a|b) [<!here>](https://e.com)",
                "a url that is not a web or mail address, or one that could end the link early, stays as written");
    }

    [Fact]
    public void SlackMrkdwn_CodeFenceAndInlineCode_Untouched()
    {
        var text = "run `**not bold**` then\n```csharp\nvar x = a ** b; // **kept**\n# not a heading\n```\n**after**";

        SlackMrkdwn.FromCommonMark(text).Should().Be(
            "run `**not bold**` then\n```csharp\nvar x = a ** b; // **kept**\n# not a heading\n```\n*after*");
    }

    // The reply from the live Slack test that showed its asterisks.
    [Fact]
    public void SlackMrkdwn_LiveReply()
    {
        var text = "Zu Ticket **19671 – Teams delivery server contract**:\n\n- verknüpft mit **!10081**\n\n**Vorschlag:** zuerst den Vertrag.";

        SlackMrkdwn.FromCommonMark(text).Should().Be(
            "Zu Ticket *19671 – Teams delivery server contract*:\n\n- verknüpft mit *!10081*\n\n*Vorschlag:* zuerst den Vertrag.");
    }

    [Fact]
    public void SlackMrkdwn_PlainText_IsUnchanged()
    {
        const string text = "2 * 3 = 6, snake_case_name and a_b, 5 ~ 6";

        SlackMrkdwn.FromCommonMark(text).Should().Be(text);
    }
}
