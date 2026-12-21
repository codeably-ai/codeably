using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534c: who an app's data call comes from — the x-codeably-viewer token its guard signed, verified under the
/// viewer key derived from the claimed PoC's own POC_GUARD_KEY, else (a preview's guard, naming the maker) from that PoC's
/// POC_VIEW_KEY (SecretScope.PocPreview). The claims count only when one of the PoC's own keys signed them and they name
/// that PoC; a token signed by another PoC's key, expired or altered proves nothing.
/// </summary>
public sealed class PocViewerTokenCheck(IPocVariableValues values, PocGuardKeys keys, PocViewerTokens tokens, TimeProvider clock)
{
    public async Task<PocViewerClaims?> VerifyAsync(string? token, CancellationToken ct)
    {
        if (tokens.ClaimedPoc(token) is not { } pocId) return null;
        var now = clock.GetUtcNow();
        var guard = await values.ReadGuardAsync(pocId, ct);
        var claims = Read(guard, PocGuardNames.GuardKey, token, now);
        if (claims is null)
            claims = Read(await values.ReadPreviewAsync(pocId, ct), PocPreviewSecretNames.ViewKey, token, now);
        return claims is not null && claims.PocId == pocId ? claims : null;
    }

    private PocViewerClaims? Read(PocVariableValues stored, string name, string? token, DateTimeOffset now) =>
        stored.Values.TryGetValue(name, out var secret) && secret.Reveal() is { Length: > 0 } key
            ? tokens.Read(keys.Derive(key, PocGuardKeys.ViewerInfo), token, now)
            : null;
}
