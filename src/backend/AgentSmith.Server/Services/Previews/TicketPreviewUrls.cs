using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Preview;
using AgentSmith.Server.Services.Pocs.SignIn;

namespace AgentSmith.Server.Services.Previews;

/// <summary>
/// 2026-12-20-7534j: the iframe src of an up ticket branch preview — https://&lt;key&gt;-preview.&lt;domain&gt;/ with a view
/// token signed with the preview's own POC_VIEW_KEY (SecretScope.Preview, never a PoC's), and the reader who asked named in
/// the second signed parameter as <see cref="PocPreviewUrls"/> names a PoC's maker (the PoC id there is 0: a branch preview
/// has none). Asking for it marks the preview active; a preview that is not up answers 409 naming its state.
/// </summary>
internal sealed class TicketPreviewUrls(
    IPocVariableValues values, PocPreviewViewToken tokens, PocPreviewRepository previews, TicketPreviewLauncher launcher,
    PocGuardKeys keys, PocViewerTokens viewers, PocSignInPerson people)
{
    public async Task<(PocPreviewUrlAnswer? Answer, PocRefusal? Refusal)> ForAsync(Preview row, ClaimsPrincipal user, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        var name = $"ticket {row.Project}/{row.Ticket}";
        if (!PocPreviewStates.IsUp(row.State))
            return (null, PocRefusal.Conflict($"The preview of {name} is {row.State ?? "not woken"}; wake it first."));
        var host = launcher.Target(row)?.HostOf(PocPreviewNames.Address(row.Key ?? string.Empty));
        var key = (await values.ReadPreviewAsync(new PreviewId(row.Id), ct)).Values.GetValueOrDefault(PocPreviewSecretNames.ViewKey)?.Reveal();
        if (host is null || string.IsNullOrEmpty(key))
            return (null, PocRefusal.Conflict($"The preview of {name} has {(host is null ? "no host: its target names no domain_pattern" : "no stored view key")}; wake it again."));
        var (token, expires) = tokens.Sign(key);
        await previews.TouchAsync(new PreviewId(row.Id), ct);
        var reader = people.Of(0, user);
        var claims = new PocViewerClaims(0, reader.Principal, reader.Name, expires.ToUnixTimeSeconds());
        var signed = viewers.Sign(keys.Derive(key, PocGuardKeys.ViewerInfo), claims, PocViewerTokens.MakerPurpose);
        return (new PocPreviewUrlAnswer(PocPreviewViewToken.Url(host, token, signed), expires), null);
    }
}
