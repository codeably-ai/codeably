using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: a maker confirms a PoC's privacy notice — for exactly what it showed them: the token they read must be
/// the token of what the PoC discloses now, so a viewer added or a slice widened in between asks them to read it again. Only
/// a PoC showing a technical connection's data has a notice, and only an audience inside the frames can be confirmed.
/// </summary>
internal sealed class PocPrivacyConfirmations(
    PocAudienceMakers makers, PocRepository pocs, PocAudienceLoader loader, PocAudienceReader reader, TimeProvider clock)
{
    public async Task<(PocAudienceView?, PocRefusal?)> ConfirmAsync(
        ClaimsPrincipal user, long pocId, PocPrivacyConfirmRequest? request, CancellationToken ct)
    {
        if (await makers.PocOfAsync(user, pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        var snapshot = await loader.LoadAsync(poc, ct);
        if (snapshot.Frames.Count == 0)
            return (null, PocRefusal.Conflict($"'{poc.Title}' shows no technical connection's data, so it has no privacy notice to confirm."));
        if (PocAudienceRule.FrameRefusal(poc.Title, poc.SignInMode, snapshot.Audience.Members.Count, snapshot.Frames) is { } outside)
            return (null, PocRefusal.Conflict(outside));
        if (request?.Token != PocPrivacyFingerprint.Token(snapshot.Audience, snapshot.Frames))
            return (null, PocRefusal.Conflict($"What '{poc.Title}' discloses changed since the notice was shown; read it again and confirm."));
        var confirmation = PocPrivacyFingerprint.Confirm(snapshot.Audience, snapshot.Frames, PocAudienceActor.Of(user), clock.GetUtcNow().UtcTicks);
        await pocs.SetPrivacyConfirmationAsync(poc.Id, JsonSerializer.Serialize(confirmation), ct);
        return (await reader.ReadAsync((await pocs.FindAsync(poc.Id, ct))!, ct), null);
    }
}
