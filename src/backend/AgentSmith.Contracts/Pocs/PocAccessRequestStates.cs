namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-20-7534e: a request for access to a PoC — open until one of its makers accepts or declines it.</summary>
public static class PocAccessRequestStates
{
    public const string Open = "open";
    public const string Accepted = "accepted";
    public const string Declined = "declined";
}
