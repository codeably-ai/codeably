using AgentSmith.Server.Services;
using AgentSmith.Server.Services.ChatThreads;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-07-8c7f: text mirrored into a chat thread, made harmless for the platform. Slack reads control sequences out
/// of a message's text — <c>&lt;!channel&gt;</c>, <c>&lt;!here&gt;</c>, <c>&lt;@U…&gt;</c>, <c>&lt;!subteam^…&gt;</c> —
/// and shows <c>&amp;lt;</c> as a literal angle bracket. Teams mentions a person only through an entity the activity
/// carries, which the mirror never sends, so Teams text stays as written.
/// </summary>
internal static class ChatThreadTextExtensions
{
    /// <summary>What a person wrote, shown literally: Slack's three escapes, and nothing parsed out of it.</summary>
    internal static string Inert(this string text, string platform) => IsSlack(platform)
        ? text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
        : text;

    /// <summary>A line the conversation says: its <c>&lt;url|label&gt;</c> links kept, its broadcasts and mentions
    /// shown as text.</summary>
    internal static string Defused(this string text, string platform) => IsSlack(platform)
        ? text.Replace("<!", "&lt;!", StringComparison.Ordinal).Replace("<@", "&lt;@", StringComparison.Ordinal)
        : text;

    /// <summary>2026-12-08-c513b: what the model wrote, in the shapes the platform renders: Slack gets mrkdwn, Teams
    /// renders the CommonMark as it stands.</summary>
    internal static string Rendered(this string text, string platform) =>
        IsSlack(platform) ? SlackMrkdwn.FromCommonMark(text) : text;

    private static bool IsSlack(string platform) =>
        string.Equals(platform, DispatcherDefaults.PlatformSlack, StringComparison.OrdinalIgnoreCase);
}
