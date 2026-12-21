using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-20-7534a: in poc-deploy and poc-publish before SealPocVariables — the PoC's POC_GUARD_KEY minted once, and a
/// PoC that signs people in refused on an installation that cannot sign anyone in: without auth.authority no token is
/// validated, and without a dashboard address (<see cref="Dialogue.DashboardAddress"/>) the guard has no sign-in page to send a viewer to.
/// 2026-12-21-0b32: also in poc-apply, poc-start, poc-stop and poc-rollback (PocRender), after PocAct: an act that settled
/// renders nothing, and one that renders no replica (a stop) serves nobody, so neither is refused for the installation.
/// </summary>
public sealed class EnsurePocSignInHandler(
    IPocVariableStore store, PocGuardKeyStore keys, PocsConfigSource config, Dialogue.DashboardAddress address, BootstrapConfig? bootstrap = null)
    : ICommandHandler<EnsurePocSignInContext>
{
    public const string AuthorityKey = "auth.authority";
    /// <summary>2026-12-21-4b12: the setting or its fallback, CODEABLY_DASHBOARD_ORIGIN.</summary>
    public const string DashboardUrlKey = Dialogue.DashboardAddress.Keys;

    public async Task<CommandResult> ExecuteAsync(EnsurePocSignInContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Pipeline.TryGet<string>(ContextKeys.PocActSettled, out var settled) && !string.IsNullOrEmpty(settled))
            return CommandResult.Ok($"Nothing to sign in to: {settled}.");
        if (context.Seeds.PocId is not { } pocId || await store.ReadAsync(pocId, cancellationToken) is not { } poc)
            return CommandResult.Fail("A PoC run's sign-in step needs the PoC it was seeded with; none was found.");
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) ? id ?? string.Empty : string.Empty;
        var (_, minted, refused) = await keys.EnsureAsync(pocId, runId, cancellationToken);
        if (refused is not null) return CommandResult.Fail($"'{poc.Name}' has no guard key: {refused}");
        var mode = poc.SignInMode ?? PocSignInModes.Tenant;
        if (PocSignInModes.SignsIn(mode) && !Stops(context.Pipeline) && Missing() is { } key)
            return CommandResult.Fail($"'{poc.Name}' signs people in ({mode}), but {key} is not set, so nobody could sign in "
                + $"to it. Set {key}, or let pocs.admin make the PoC public.");
        return CommandResult.Ok($"'{poc.Name}' is {mode}; its guard key is {(minted ? "minted" : "kept")}.");
    }

    private static bool Stops(PipelineContext pipeline) =>
        pipeline.TryGet<PocDesiredState>(ContextKeys.PocDesiredState, out var desired) && desired is { Replicas: 0 };

    private string? Missing()
    {
        if (string.IsNullOrWhiteSpace(bootstrap?.Auth?.Authority)) return AuthorityKey;
        return address.AddressOf(config.All().Dialogue) is null ? DashboardUrlKey : null;
    }
}
