using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: who a PoC lets in, asked by the sign-in code route for every sign-in and by the data layer on every app
/// call (2026-12-20-7534a's seam, which this replaces). Public: anyone. Its makers: always. Anyone else only while its audience
/// stays inside its technical connections' frames and its privacy confirmation covers what it discloses (PocAudienceRule) —
/// a public PoC too, which a technical connection's frame never allows; then public and tenant let everyone in, named its
/// listed viewers — a sub listed or pinned, or a typed email matched case-insensitively
/// on a row nobody has pinned, which this sign-in then pins. A PoC that does not exist or is deleted lets nobody in.
/// </summary>
internal sealed class PocAudienceAdmission(IServiceScopeFactory scopes) : IPocSignInAdmission
{
    public async Task<string?> RefusalAsync(PocSignInViewer viewer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        using var scope = scopes.CreateScope();
        var poc = await scope.ServiceProvider.GetRequiredService<PocRepository>().FindAsync(viewer.PocId, ct);
        if (poc is null || poc.LiveName is null) return "This PoC does not exist.";
        if (poc.HasMaker(viewer.Principal)) return null;
        var repository = scope.ServiceProvider.GetRequiredService<PocViewerRepository>();
        var viewers = await repository.ListAsync(poc.Id, ct);
        var audience = new PocAudience(poc.Id, poc.Title, poc.SignInMode, DbPocAudienceStore.Members(poc, viewers),
            DbPocAudienceStore.Confirmation(poc.PrivacyConfirmation));
        // The rule's sentence names the audience and the connections: it is for the makers, never for the person refused.
        var connections = scope.ServiceProvider.GetRequiredService<IPocConnectionFrames>(); // scoped: it reads the PoC's rows
        if (PocAudienceRule.WhyNot(audience, await connections.TechnicalAsync(poc.Id, ct)) is not null)
            return $"'{poc.Title}' lets nobody but its makers in until they confirm who may see the data it shows.";
        if (poc.SignInMode != PocSignInModes.Named || await IsListedAsync(repository, viewers, viewer, ct)) return null;
        return $"'{poc.Title}' is open to the people its makers name, and you are not one of them.";
    }

    private static async Task<bool> IsListedAsync(
        PocViewerRepository repository, IReadOnlyList<PocViewer> viewers, PocSignInViewer viewer, CancellationToken ct)
    {
        if (viewers.Any(v => v.Principal == viewer.Principal)) return true;
        var email = viewer.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || viewers.FirstOrDefault(v => v.Principal is null && v.Email == email) is not { } row)
            return false;
        // Of two first sign-ins of one person, the second finds the row pinned to them already.
        return await repository.PinAsync(row.Id, viewer.Principal, ct) || await repository.ListsAsync(row.PocId, viewer.Principal, ct);
    }
}
