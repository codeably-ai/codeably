using AgentSmith.Contracts.Commands;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Application.Services.Admin;

/// <summary>
/// 2026-11-17-f3a8a: the steps of the runs on the installation. Called by the server's composition only, which
/// replaces the empty tool surface and the answer-only outcome with its own.
/// </summary>
public static class AdminPipelineExtensions
{
    public static IServiceCollection AddAdminPipelines(this IServiceCollection services)
    {
        services.TryAddSingleton<IAdminToolSurface, NoAdminTools>();
        services.TryAddSingleton<IAdminTurnOutcome, AnswerOnlyAdminOutcome>();
        services.AddTransient<AdminTurnTools>();
        services.AddTransient<ICommandHandler<AdminAssistantTurnContext>, AdminAssistantTurnHandler>();
        // 2026-12-06-d153d: the chat front desk's turn, on the same agent; the server replaces the empty tool surface.
        services.TryAddSingleton<FrontDesk.IFrontDeskToolSurface, FrontDesk.NoFrontDeskTools>();
        services.AddTransient<ICommandHandler<FrontDeskTurnContext>, FrontDeskTurnHandler>()
            .AddTransient<ICommandHandler<CollectFrontDeskReplyContext>, CollectFrontDeskReplyHandler>();
        // 2026-11-17-f3a8c: the config run.
        services.AddSingleton<ConfigEntityKinds>().AddScoped<OrphanedSecretValues>().AddScoped<ConfigChangeApplier>().AddScoped<ConnectionChangesApproval>() /* 2026-12-20-7534b */.TryAddSingleton<ConfigChangedSignal>();
        services.AddTransient<ICommandHandler<ApplyConfigChangesContext>, ApplyConfigChangesHandler>();
        // 2026-11-17-f3a8d: the secret run.
        services.AddScoped<SecretWrite>().AddTransient<ICommandHandler<WriteSecretContext>, WriteSecretHandler>();
        // 2026-11-30-9f35a: the project-secrets run writes through the same SecretWrite, in the project's scope.
        services.TryAddSingleton<Contracts.Services.IProjectConfigRows, Secrets.NoProjectConfigRows>();
        services.TryAddSingleton<Contracts.Services.IProjectSecretStates, Secrets.NoProjectSecretStates>(); // 2026-11-30-9f35d
        services.TryAddSingleton<Secrets.SecretAnswer>();
        services.TryAddSingleton<Secrets.SecretShapeList>(); // 2026-12-14-666ce
        services.TryAddSingleton<Secrets.MessageSecretGuard>();
        services.AddSingleton<Secrets.SecretNameRule>().AddSingleton<Secrets.ProjectSecretRules>().AddTransient<Secrets.ProjectSecretReferences>()
            .AddTransient<ICommandHandler<WriteProjectSecretsContext>, WriteProjectSecretsHandler>();
        // 2026-11-23-933dg: the poc-variables run writes its secrets through the same SecretWrite, in the PoC's scope.
        services.AddScoped<Pocs.Variables.PocVariableWriter>()
            .AddTransient<ICommandHandler<WritePocVariablesContext>, WritePocVariablesHandler>();
        // 2026-12-07-77d3b: EnsurePocDatabase writes DB_URL and DB_SCHEMA through the same SecretWrite, in the PoC's scope.
        services.AddScoped<Pocs.Database.PocDatabaseVariableWriter>()
            .AddTransient<ICommandHandler<EnsurePocDatabaseContext>, EnsurePocDatabaseHandler>();
        // 2026-12-20-7534a: EnsurePocSignIn mints POC_GUARD_KEY through the same SecretWrite, in the guard's scope.
        services.AddSingleton<Pocs.SignIn.PocGuardKeys>().AddSingleton<Pocs.SignIn.PocViewerTokens>().AddSingleton<Pocs.SignIn.PocViewerTokenCheck>() // 7534c
            .AddTransient<Pocs.SignIn.PocGuardKeyStore>()
            .AddTransient<ICommandHandler<EnsurePocSignInContext>, EnsurePocSignInHandler>();
        // 2026-12-07-77d3e: the preview's seal step mints its tokens and DB_URL through the same SecretWrite, in its own scope.
        services.AddTransient<Pocs.Preview.PocPreviewSecrets>()
            .AddTransient<ICommandHandler<PocPreviewSealContext>, PocPreviewSealHandler>();
        // 2026-11-23-c81ee: the poc-upload-purge run deletes old uploads.
        services.AddTransient<ICommandHandler<PurgePocUploadsContext>, PurgePocUploadsHandler>();
        services.AddTransient<ICommandHandler<PurgeDataAccessContext>, PurgeDataAccessHandler>(); // 2026-12-20-7534f
        // 2026-12-02-765fb: the poc-remove run deletes the PoC's secrets through the same SecretWrite, then its rows.
        services.TryAddSingleton<Contracts.Pocs.IPocRemovalStore, Pocs.Removal.NoPocRemovalStore>();
        services.AddTransient<Pocs.Removal.PocSecretRemoval>().AddTransient<ICommandHandler<PocRemoveContext>, PocRemoveHandler>();
        // 2026-12-21-5fc2: the branch-cleanup run's second step removes closed tickets' previews, their secrets through the same removal.
        services.AddTransient<Pocs.Preview.BranchPreviewRemoval>()
            .AddTransient<ICommandHandler<RemoveBranchPreviewsContext>, RemoveBranchPreviewsHandler>();
        // 2026-11-29-c7c2f: the repair run — one handler over the repair kinds, previewed by the same planner the route uses.
        services.AddScoped<Repairs.IRepairKind, Repairs.QueueDropRepair>().AddScoped<Repairs.IRepairKind, Repairs.QueueRequeueRepair>()
            .AddScoped<Repairs.IRepairKind, Repairs.SeriesStopRepair>().AddScoped<Repairs.IRepairKind, Repairs.SeriesDeleteRepair>()
            .AddScoped<Repairs.IRepairKind, Repairs.TranscriptCleanRepair>().AddScoped<Repairs.RepairPlanner>()
            .AddTransient<ICommandHandler<ApplyRepairContext>, ApplyRepairHandler>();
        // 2026-12-03-2ab4d: the theme-read run — one vision call on the admin agent, checked by the theme rule.
        services.AddTransient<Theme.ThemeDraftCall>().AddTransient<ICommandHandler<ReadThemeFromImagesContext>, ReadThemeFromImagesHandler>();
        return services;
    }
}
