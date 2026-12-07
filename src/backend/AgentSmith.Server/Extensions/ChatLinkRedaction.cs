using System.Text.RegularExpressions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153a: a chat link code is a credential for its lifetime, so text that is logged has it replaced. Slack
/// sends the bot's own direct message back as an event, and its body would otherwise carry the code into the log.
/// 2026-12-07-8c7f: so is the six-digit code that finishes a link — a message that is nothing but six digits (as a
/// whole line, or as an event's text field, Slack's phone-number wrapper included) is logged without them.
/// </summary>
internal static partial class ChatLinkRedaction
{
    internal static string WithoutChatLinkCodes(this string text)
    {
        var redacted = EventText().Replace(LinkCode().Replace(text, "link=…"), "\"text\":\"…\"");
        return WholeCode().IsMatch(redacted) ? "…" : redacted;
    }

    [GeneratedRegex(@"link=[A-Za-z0-9_\-%]+")]
    private static partial Regex LinkCode();

    [GeneratedRegex(@"""text""\s*:\s*""\s*(?:<tel:[^""]*>|\d{3}[ \-]?\d{3})\s*""")]
    private static partial Regex EventText();

    [GeneratedRegex(@"^\s*(?:<tel:[^>]*>|\d{3}[ \-]?\d{3})\s*$")]
    private static partial Regex WholeCode();
}
