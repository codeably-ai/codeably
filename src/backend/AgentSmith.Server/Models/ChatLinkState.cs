namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153a: where a chat account stands with its dashboard sign-in.</summary>
public enum ChatLinkState
{
    /// <summary>Never linked, or no link can exist on this installation.</summary>
    Unlinked,

    /// <summary>Linked, and the link's token is live.</summary>
    Linked,

    /// <summary>Linked once, but the token was revoked, expired, or hashed under a retired master key.</summary>
    Ended,
}
