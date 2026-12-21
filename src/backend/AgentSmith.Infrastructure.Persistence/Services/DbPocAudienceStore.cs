using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>
/// 2026-12-20-7534e: IPocAudienceStore over the PoC row, its makers and its viewers, a scope per read — the DbPocVariableStore
/// pattern. The owner and each co-maker are members keyed by their sub, each viewer by its row id; a viewer who became a
/// maker counts once.
/// </summary>
public sealed class DbPocAudienceStore(IServiceScopeFactory scopeFactory) : IPocAudienceStore
{
    public async Task<PocAudience?> ReadAsync(long pocId, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        if (await scope.ServiceProvider.GetRequiredService<PocRepository>().FindAsync(pocId, ct) is not { } poc) return null;
        var viewers = await scope.ServiceProvider.GetRequiredService<PocViewerRepository>().ListAsync(pocId, ct);
        return new PocAudience(poc.Id, poc.Title, poc.SignInMode, Members(poc, viewers), Confirmation(poc.PrivacyConfirmation));
    }

    public static IReadOnlyList<PocAudienceMember> Members(Poc poc, IReadOnlyList<PocViewer> viewers)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(viewers);
        return [new PocAudienceMember(MakerKey(poc.Owner), poc.OwnerName),
            .. poc.Makers.Select(m => new PocAudienceMember(MakerKey(m.Principal), m.Name)),
            .. viewers.Where(v => v.Principal is null || !poc.HasMaker(v.Principal)).Select(v => new PocAudienceMember($"viewer:{v.Id}", v.Name))];
    }

    public static PocPrivacyConfirmation? Confirmation(string? json) =>
        string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<PocPrivacyConfirmation>(json);

    private static string MakerKey(string principal) => $"maker:{principal}";
}
