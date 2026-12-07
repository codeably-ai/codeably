namespace AgentSmith.Server.Models;

/// <summary>2026-12-07-8c7f: what became of a confirmation code a chat account typed.</summary>
public enum ChatLinkCompletionOutcome
{
    /// <summary>The code matched: the token is issued and the account linked.</summary>
    Linked,

    /// <summary>The code did not match; attempts remain.</summary>
    Missed,

    /// <summary>The attempts are used up: the confirmation no longer works.</summary>
    Voided,

    /// <summary>The code matched, but no token could be issued.</summary>
    Failed,
}
