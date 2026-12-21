using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: the code route's work. A browser sign-in — never a personal token — asks for a code for one PoC; the
/// PoC's admission decides; the code is stored as its hash with the PoC, the person and the guard's state for
/// <see cref="Lifetime"/>, and the answer is the PoC's own /__codeably/callback with the code, the state and a return path
/// on the PoC's host.
/// </summary>
internal sealed class PocSignInCodes(
    PocRepository pocs, PocSignInCodeRepository codes, IPocSignInAdmission admission, PocSignInPerson people,
    PocSignInCodeHashes hashes, PocSignInRequestCheck check, TimeProvider clock)
{
    public const string CallbackPath = "/__codeably/callback";

    /// <summary>How long a code works — the browser's hop from the sign-in page to the guard.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60); // not a limit: a one-time code's validity, as the spec fixes it

    private const int CodeBytes = 32; // not a limit: a 256-bit code

    public async Task<(PocSignInCodeAnswer? Answer, PocRefusal? Refusal)> IssueAsync(
        ClaimsPrincipal user, PocSignInCodeRequest? request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.PersonalTokenId() is not null)
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, "A personal access token cannot sign in to a PoC; sign in with the browser."));
        if (user.Identity?.IsAuthenticated != true) return (null, new PocRefusal(StatusCodes.Status401Unauthorized, "Sign in first."));
        var poc = request?.Poc is { } id ? await pocs.FindAsync(id, ct) : null;
        if (poc is null || poc.LiveName is null) return (null, PocRefusal.NotFound);
        var (host, path, bad) = check.Check(poc, request!);
        if (bad is not null) return (null, bad);
        var viewer = people.Of(poc.Id, user);
        if (await admission.RefusalAsync(viewer, ct) is { } refused)
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, refused));
        return await StoreAsync(poc, viewer, request!.State!, host!, path!, ct);
    }

    private async Task<(PocSignInCodeAnswer?, PocRefusal?)> StoreAsync(
        Poc poc, PocSignInViewer viewer, string state, string host, string path, CancellationToken ct)
    {
        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CodeBytes));
        if (hashes.HashOf(code) is not { } hash)
            return (null, new PocRefusal(StatusCodes.Status503ServiceUnavailable, "No master key is configured, so no sign-in code can be kept."));
        var now = clock.GetUtcNow();
        await codes.AddAsync(new PocSignInCode
        {
            CodeHash = hash, PocId = poc.Id, Principal = viewer.Principal, Name = Fitted(viewer.Name), Email = viewer.Email is { } e ? Fitted(e) : null,
            State = state, ExpiresAt = now + Lifetime,
        }, now, ct);
        var query = $"code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(state)}&return={Uri.EscapeDataString(path)}";
        return (new PocSignInCodeAnswer($"https://{host}{CallbackPath}?{query}"), null);
    }

    // A display name or email is handed back, not matched, so a longer one is cut to the column rather than refused.
    private static string Fitted(string text) =>
        text.Length <= Infrastructure.Persistence.Models.PersistenceLimits.IndexedString ? text : text[..Infrastructure.Persistence.Models.PersistenceLimits.IndexedString];
}
