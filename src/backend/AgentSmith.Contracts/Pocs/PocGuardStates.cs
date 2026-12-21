namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-21-0b32: Pocs.GuardState — none (never rendered behind its guard, or rendered without it since), rendered (the
/// last GitOps commit rendered the guard in front of a PoC that signs people in), verified (the live check saw its root
/// send an anonymous caller to codeably's sign-in page) and missing (the live check saw no such redirect).
/// </summary>
public static class PocGuardStates
{
    public const string None = "none";
    public const string Rendered = "rendered";
    public const string Verified = "verified";
    public const string Missing = "missing";
}
