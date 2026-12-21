using System.Security.Claims;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-20-7534a: a route whose callers are not noted as observed callers — the PoC sign-in, where a viewer of a PoC
/// signs in who is nobody a maker or an admin picks from. <see cref="UnnotedCallerMiddleware"/> marks the request's principal
/// with an unauthenticated identity of its own before authorization runs, and the resolver notes no marked caller. The mark
/// only ever withholds a note; it grants nothing.
/// </summary>
internal sealed record UnnotedCaller
{
    internal const string ClaimType = "codeably:unnoted";

    internal static bool IsMarked(ClaimsPrincipal caller) =>
        caller.Identities.Any(i => !i.IsAuthenticated && i.HasClaim(c => c.Type == ClaimType));

    internal static void Mark(ClaimsPrincipal caller) => caller.AddIdentity(new ClaimsIdentity([new Claim(ClaimType, "true")]));
}
