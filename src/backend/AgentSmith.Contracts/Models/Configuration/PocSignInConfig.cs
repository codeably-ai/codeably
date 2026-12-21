namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-20-7534a: a PoC's sign-in, from <c>pocs.sign_in</c>. A person the guard signed in keeps their session for
/// <see cref="SessionHours"/>; the guard sends them through the sign-in again after it.
/// </summary>
public sealed class PocSignInConfig
{
    public const string SessionHoursKey = "pocs.sign_in.session_hours";

    /// <summary>Hours a guard's session cookie holds. Default 8, a working day.</summary>
    public int SessionHours { get; set; } = 8;

    public IReadOnlyList<string> Problems() =>
        SessionHours < 1
            ? [$"{SessionHoursKey} is {SessionHours}; it must be 1 or more, because a session that ends at once sends every "
                + "viewer back to the sign-in on each request"]
            : [];
}
