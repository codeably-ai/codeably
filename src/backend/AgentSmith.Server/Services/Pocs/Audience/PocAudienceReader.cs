using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: a PoC's Audience panel as it stands — its viewers, its open requests, its technical connections' frames
/// and the privacy notice (pocs.audience.privacy_notice) with {connections} and {audience} filled in.
/// </summary>
internal sealed class PocAudienceReader(PocAudienceLoader loader, PocAccessRequestRepository requests, TicketProjects projects)
{
    public async Task<PocAudienceView> ReadAsync(Infrastructure.Persistence.Entities.Poc poc, CancellationToken ct)
    {
        var snapshot = await loader.LoadAsync(poc, ct);
        var open = await requests.OpenAsync(poc.Id, ct);
        var pocs = projects.Config().Pocs;
        return new PocAudienceView(poc.SignInMode,
            [.. snapshot.Viewers.Select(v => new PocViewerView(v.Id, v.Name, v.Email, v.Principal is not null))],
            [.. open.Select(r => new PocAccessRequestView(r.Id, r.Name, r.Email, new DateTimeOffset(r.AtTicks, TimeSpan.Zero)))],
            [.. snapshot.Frames.Select(f => new PocConnectionFrameView(f.Name, f.MaxPeople, f.Note))],
            Notice(snapshot, pocs.Audience.PrivacyNotice), pocs.SignIn.SessionHours);
    }

    private static PocPrivacyNoticeView Notice(PocAudienceSnapshot snapshot, PocPrivacyNoticeConfig texts)
    {
        var connections = string.Join(", ", snapshot.Frames.Select(f => f.Name));
        var audience = string.Join(", ", snapshot.Audience.Members.Select(m => m.Name));
        string Fill(string text) => text.Replace("{connections}", connections, StringComparison.Ordinal)
            .Replace("{audience}", audience, StringComparison.Ordinal);
        var confirmed = snapshot.Audience.Confirmed;
        return new PocPrivacyNoticeView(Fill(texts.EnText()), Fill(texts.DeText()), snapshot.Frames.Count > 0,
            PocPrivacyFingerprint.Token(snapshot.Audience, snapshot.Frames), confirmed?.By, confirmed is null ? null : new DateTimeOffset(confirmed.AtTicks, TimeSpan.Zero),
            PocAudienceRule.WhyNot(snapshot.Audience, snapshot.Frames));
    }
}
