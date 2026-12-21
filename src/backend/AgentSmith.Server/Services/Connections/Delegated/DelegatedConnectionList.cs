using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-20-7534d: Your connections — the caller's own grants with their state, last use and the PoCs they allowed;
/// a PoC that is gone is left out. Nobody else's grant is ever listed here.</summary>
internal sealed class DelegatedConnectionList(DelegatedGrantStore grants, IConfigStore store, IServiceScopeFactory scopes)
{
    public async Task<IReadOnlyList<DelegatedGrantView>> OfAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var principal = SpecDialogOwnership.PrincipalOf(user);
        var consents = await grants.ConsentsOfAsync(principal, ct);
        var titles = await TitlesAsync(consents.Select(c => c.PocId).Distinct().ToList(), ct);
        var catalog = store.GetMcpServers();
        return [.. (await grants.OfAsync(principal, ct)).Select(g => new DelegatedGrantView(
            g.Id, g.Connection, catalog.FirstOrDefault(c => ConfigNames.AreSame(c.Id, g.Connection))?.Mailbox, g.State,
            new DateTimeOffset(g.GrantedAtTicks, TimeSpan.Zero), g.LastUsedAtTicks is { } used ? new DateTimeOffset(used, TimeSpan.Zero) : null,
            [.. consents.Where(c => ConfigNames.AreSame(c.Connection, g.Connection) && titles.ContainsKey(c.PocId))
                .Select(c => new DelegatedConsentView(c.PocId, titles[c.PocId], new DateTimeOffset(c.AtTicks, TimeSpan.Zero)))]))];
    }

    private async Task<IReadOnlyDictionary<long, string>> TitlesAsync(IReadOnlyList<long> ids, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var pocs = scope.ServiceProvider.GetRequiredService<PocRepository>();
        var titles = new Dictionary<long, string>();
        foreach (var id in ids)
            if (await pocs.FindAsync(id, ct) is { } poc) titles[id] = poc.Title;
        return titles;
    }
}
