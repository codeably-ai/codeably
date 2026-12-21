namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the guard's own secret — POC_GUARD_KEY, held by codeably (scope poc-guard:&lt;id&gt;) and the
/// guard container only, never by the app. Reserved: a PoC variable of this name is refused.</summary>
public static class PocGuardNames
{
    public const string GuardKey = "POC_GUARD_KEY";

    public static IReadOnlySet<string> Reserved { get; } = new HashSet<string>([GuardKey], StringComparer.Ordinal);
}
