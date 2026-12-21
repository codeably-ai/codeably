using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: reads a PoC's audience snapshot — its viewers, its technical connections and its confirmation.</summary>
internal sealed class PocAudienceLoader(PocViewerRepository viewers, IPocConnectionFrames connections)
{
    public async Task<PocAudienceSnapshot> LoadAsync(Poc poc, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var rows = await viewers.ListAsync(poc.Id, ct);
        var frames = await connections.TechnicalAsync(poc.Id, ct);
        var audience = new PocAudience(poc.Id, poc.Title, poc.SignInMode, DbPocAudienceStore.Members(poc, rows),
            DbPocAudienceStore.Confirmation(poc.PrivacyConfirmation));
        return new PocAudienceSnapshot(poc, rows, frames, audience);
    }
}
