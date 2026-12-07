using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>2026-12-06-d153a: the chat lines that offer the link, in English like every chat reply.</summary>
internal sealed class ChatLinkReplies
{
    /// <summary>The direct message carrying the link; <paramref name="ended"/> says an earlier link stopped working.</summary>
    public string Offer(string platform, string url, int minutes, bool ended) =>
        (ended
            ? $"Your {Name(platform)} account's link to your dashboard sign-in has ended: its token was revoked, expired "
              + "or issued under a master key this server no longer holds. Link it again here: "
            : $"Link this {Name(platform)} account to your dashboard sign-in, so codeably knows who you are here: ")
        + $"{url}\nOpen it signed in and confirm; the page then shows a six-digit code. Type that code here, in this "
        + $"direct message, to finish. The link works for {minutes} minutes (dialogue.chat_link_minutes). If someone else "
        + "asks you for a code from that page, don't give it to them. Your message is handled as usual.";

    /// <summary>2026-12-07-8c7f: the answer to a typed confirmation code.</summary>
    public string Completion(string platform, ChatLinkCompletionResult result) => result.Outcome switch
    {
        ChatLinkCompletionOutcome.Linked =>
            $"Linked: this {Name(platform)} account now acts as {result.Detail} on codeably. The link is a personal token "
            + "under Your identity on the dashboard; revoking it ends the link.",
        ChatLinkCompletionOutcome.Missed =>
            $"That is not the code the link page shows. {result.Remaining} more {(result.Remaining == 1 ? "try" : "tries")} "
            + "before it stops working (dialogue.chat_link_attempts).",
        ChatLinkCompletionOutcome.Voided =>
            "That was the last try (dialogue.chat_link_attempts): the code no longer works. Send me another message for a new link.",
        _ => $"The code matched, but the link could not be finished: {result.Detail}",
    };

    /// <summary>The line asking for a direct message, said in a channel where the link itself must not go.</summary>
    public string ChannelLine(string platform) =>
        $"To act here as yourself, send me a direct message: I answer with a link that connects your {Name(platform)} "
        + "account to your dashboard sign-in.";

    /// <summary>The platform as people write it: Slack, Teams.</summary>
    public string Name(string platform) => platform.ToLowerInvariant() switch
    {
        DispatcherDefaults.PlatformSlack => "Slack",
        DispatcherDefaults.PlatformTeams => "Teams",
        _ => platform,
    };
}
