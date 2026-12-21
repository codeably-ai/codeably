namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-21-09b1a: what a technical mail connection's scope Test found. unrestricted: the app token's roles hold a tenant-wide
/// mail grant, or the probe mailbox answered; scoped: the mailbox answered and the probe was refused (403 ErrorAccessDenied);
/// no_access: the mailbox itself was refused; failed: anything else, a probe that does not exist included. Only scoped reads.
/// </summary>
public static class ConnectionScopeStates
{
    public const string Unrestricted = "unrestricted";
    public const string Scoped = "scoped";
    public const string NoAccess = "no_access";
    public const string Failed = "failed";
}
