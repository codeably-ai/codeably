using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Services.Data;

/// <summary>
/// 2026-12-20-7534c: the data caller of an app request, taken from the guard-signed x-codeably-viewer alone — nothing the
/// app says about itself counts. No valid token: 401. A PoC that is gone or public: 403 (a public PoC signs nobody in, so
/// its data would reach anyone). Then admission is asked again on every call (7534e's audience), so a viewer removed from
/// the audience loses data access at once, though the app's own session lasts until it ends.
/// </summary>
internal sealed class DataAppCaller(PocViewerTokenCheck tokens, IPocSignInAdmission admission, IServiceScopeFactory scopes)
{
    public async Task<(DataCaller? Caller, PocRefusal? Refusal)> ResolveAsync(string? token, CancellationToken ct)
    {
        if (await tokens.VerifyAsync(token, ct) is not { } claims)
            return (null, new PocRefusal(StatusCodes.Status401Unauthorized, $"No valid {PocViewerTokens.Header} token: the PoC's guard signs one for every request."));
        if (await ModeAsync(claims.PocId, ct) is not { } mode)
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, "This PoC does not exist."));
        if (mode == PocSignInModes.Public)
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, "A public PoC signs nobody in, so it reads no connection's data."));
        if (await admission.RefusalAsync(new PocSignInViewer(claims.PocId, claims.Principal, claims.Name, null), ct) is { } refused)
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, refused));
        return (DataCaller.App(claims.PocId, claims.Principal, claims.Name), null);
    }

    private async Task<string?> ModeAsync(long pocId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var poc = await scope.ServiceProvider.GetRequiredService<PocRepository>().FindAsync(pocId, ct);
        return poc is null || poc.LiveName is null ? null : poc.SignInMode;
    }
}
