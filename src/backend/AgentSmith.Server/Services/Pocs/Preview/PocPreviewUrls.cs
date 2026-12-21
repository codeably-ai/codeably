using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the iframe src of an up preview — https://&lt;address&gt;-preview.&lt;domain&gt;/ with a view token signed
/// with the preview's POC_VIEW_KEY (<see cref="PocPreviewViewToken"/>); asking for it marks the preview active. A preview
/// that is not up answers 409 naming its state. 2026-12-20-7534a: the address names the maker who asked for it in a second
/// signed parameter, so the preview's guard hands the app a viewer token naming them; an older guard ignores it.
/// </summary>
internal sealed class PocPreviewUrls(
    IPocVariableValues values, PocPreviewViewToken tokens, PocPreviewRepository previews, TicketProjects projects,
    PocGuardKeys keys, PocViewerTokens viewers, SignIn.PocSignInPerson people)
{
    public async Task<(PocPreviewUrlAnswer? Answer, PocRefusal? Refusal)> ForAsync(Poc poc, ClaimsPrincipal user, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        if (!PocPreviewStates.IsUp(poc.Preview?.State))
            return (null, PocRefusal.Conflict($"The preview of '{poc.Name}' is {poc.Preview?.State ?? "not woken"}; wake it first."));
        var host = projects.Config().Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))
            ?.HostOf(PocPreviewNames.Address(poc.Address));
        var key = (await values.ReadPreviewAsync(poc.Id, ct)).Values.GetValueOrDefault(PocPreviewSecretNames.ViewKey)?.Reveal();
        if (host is null || string.IsNullOrEmpty(key))
            return (null, PocRefusal.Conflict($"The preview of '{poc.Name}' has {(host is null ? "no host: its target names no domain_pattern" : "no stored view key")}; wake it again."));
        var (token, expires) = tokens.Sign(key);
        await previews.TouchAsync(poc.Id, ct);
        var maker = people.Of(poc.Id, user);
        var claims = new PocViewerClaims(poc.Id, maker.Principal, maker.Name, expires.ToUnixTimeSeconds());
        var signed = viewers.Sign(keys.Derive(key, PocGuardKeys.ViewerInfo), claims, PocViewerTokens.MakerPurpose);
        return (new PocPreviewUrlAnswer(PocPreviewViewToken.Url(host, token, signed), expires), null);
    }
}
