using System.Security.Cryptography;
using System.Text;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: the exchange's work. A guard that proved itself turns a code into the person it names — once: the
/// code is taken by the first exchange whatever its outcome, belongs to the proving PoC, has not expired and was issued for
/// the guard's own state. Every refusal of a code reads the same, so the answer tells nobody which part was wrong.
/// </summary>
internal sealed class PocSignInExchange(
    PocGuardCredentials guards, PocSignInCodeRepository codes, PocSignInCodeHashes hashes, TicketProjects projects, TimeProvider clock)
{
    private const string Refused = "The sign-in code is unknown, used, expired or not this PoC's; sign in again.";

    public async Task<(PocSignInExchangeAnswer? Answer, PocRefusal? Refusal)> ExchangeAsync(
        string? authorization, PocSignInExchangeRequest? request, CancellationToken ct)
    {
        if (await guards.ProvenPocAsync(authorization, ct) is not { } pocId)
            return (null, new PocRefusal(StatusCodes.Status401Unauthorized, "The guard did not prove itself."));
        if (request?.Code is not { Length: > 0 } code || request.State is not { Length: > 0 } state)
            return (null, PocRefusal.BadRequest("An exchange names a code and a state."));
        var row = hashes.HashOf(code) is { } hash ? await codes.TakeAsync(hash, ct) : null;
        var now = clock.GetUtcNow();
        if (row is null || row.PocId != pocId || row.ExpiresAt <= now || !SameState(row.State, state))
            return (null, PocRefusal.BadRequest(Refused));
        var expires = now.AddHours(projects.Config().Pocs.SignIn.SessionHours).ToUnixTimeSeconds();
        return (new PocSignInExchangeAnswer(new PocSignInUser(row.Principal, row.Email, row.Name), expires), null);
    }

    private static bool SameState(string stored, string given) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(given));
}
