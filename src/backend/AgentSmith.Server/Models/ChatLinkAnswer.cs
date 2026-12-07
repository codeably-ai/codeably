namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153a: the answer to a link preview or confirmation — the link, or the status and why not.</summary>
public sealed record ChatLinkAnswer(int Status, string? Error, ChatLinkView? Link)
{
    public static ChatLinkAnswer Of(ChatLinkView link) => new(StatusCodes.Status200OK, null, link);

    public static ChatLinkAnswer Refused(int status, string error) => new(status, error, null);
}
