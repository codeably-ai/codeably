using System.Text.RegularExpressions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153a: a chat link code is a credential for its lifetime — whoever holds it binds the chat account to
/// their own sign-in — so text that is logged has it replaced. Slack sends the bot's own direct message back as an
/// event, and its body would otherwise carry the code into the log.
/// </summary>
internal static partial class ChatLinkRedaction
{
    internal static string WithoutChatLinkCodes(this string text) => LinkCode().Replace(text, "link=…");

    [GeneratedRegex(@"link=[A-Za-z0-9_\-%]+")]
    private static partial Regex LinkCode();
}
