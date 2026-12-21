using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: who a PoC lets in, by its mode — public: anyone; tenant: everyone the installation's authority signs
/// in; named: its makers (its owner and co-makers). A PoC that does not exist or is deleted lets nobody in.
/// </summary>
internal sealed class PocSignInAdmission(IServiceScopeFactory scopes) : IPocSignInAdmission
{
    public async Task<string?> RefusalAsync(PocSignInViewer viewer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        using var scope = scopes.CreateScope();
        var poc = await scope.ServiceProvider.GetRequiredService<PocRepository>().FindAsync(viewer.PocId, ct);
        if (poc is null || poc.LiveName is null) return "This PoC does not exist.";
        if (poc.SignInMode != PocSignInModes.Named || poc.HasMaker(viewer.Principal)) return null;
        return $"'{poc.Title}' is open to the people its makers name, and you are not one of them.";
    }
}
