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
        + $"{url}\nThe link works once, for {minutes} minutes (dialogue.chat_link_minutes), because whoever opens it "
        + "binds this account to their own sign-in. Your message is handled as usual.";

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
