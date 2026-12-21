namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-21-09b1b: a mailbox access request's states — open until an admin marks it done (the steps were run
/// outside codeably) or declines it, each with an optional note the requester reads.</summary>
public static class ConnectionAccessRequestStates
{
    public const string Open = "open";
    public const string Done = "done";
    public const string Declined = "declined";
}
