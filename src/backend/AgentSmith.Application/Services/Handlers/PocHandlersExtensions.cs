using AgentSmith.Application.Services.Data;
using AgentSmith.Application.Services.Investigation;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Acts;
using AgentSmith.Application.Services.Pocs.Build;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Lifetime;
using AgentSmith.Application.Services.Pocs.Scan;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>2026-11-23-933db: the PoC runs' steps, the preset guard every run passes, and the defaults a composition
/// without a database keeps: no project is a PoC project and no PoC row exists to take in.</summary>
public static class PocHandlersExtensions
{
    public static IServiceCollection AddPocHandlers(this IServiceCollection services)
    {
        services.TryAddSingleton<IPocProjects, NoPocProjects>();
        services.TryAddSingleton<IPocIntakeStore, NoPocIntakeStore>();
        services.TryAddSingleton<IPocMaskValues, NoPocMaskValues>(); // 2026-11-23-933dg
        services.TryAddSingleton<IPocVariableValues, NoPocVariableValues>();
        services.TryAddSingleton<IPocVariableStore, Pocs.Variables.NoPocVariableStore>();
        services.TryAddSingleton<IPocVariableStates, Pocs.Variables.NoPocVariableStates>(); // 2026-12-14-666cd
        services.TryAddSingleton<IPocSealFingerprint, Pocs.Sealing.NoPocSealFingerprint>();
        services.TryAddSingleton<IPocAudienceStore, Pocs.Audience.NoPocAudienceStore>(); // 2026-12-20-7534e
        services.TryAddSingleton<IPocConnectionFrames, Pocs.Audience.NoPocConnectionFrames>(); // 7534e: until 2026-12-20-7534b assigns connections
        services.TryAddSingleton<Contracts.Data.IAssignedConnections, Data.NoAssignedConnections>(); // 2026-12-20-7534c
        services.AddDataLayer(); // 2026-12-20-7534c
        services.AddInvestigation(); // 2026-12-20-7534h
        DeployWatch.DeployWatchRegistrations.AddDeployWatch(services); // 2026-12-20-7534i
        services.AddTransient<ICommandHandler<PocAudienceGateContext>, PocAudienceGateHandler>();
        services.AddSingleton<Secrets.RunMasking>().AddSingleton<Secrets.SecretNameRule>().AddSingleton<Pocs.Variables.PocVariableRules>()
            .AddTransient<Pocs.Variables.PocVariableAnswer>() // 2026-12-14-666cd
            .AddTransient<Pocs.Sealing.PocSealPlanner>().AddTransient<Pocs.Sealing.PocSealer>()
            .AddTransient<ICommandHandler<SealPocVariablesContext>, SealPocVariablesHandler>();
        services.AddSingleton<Pocs.Database.PocDatabasePasswordMint>().AddTransient<Pocs.Database.PocDatabaseAdmin>() // 2026-12-07-77d3b
            .AddTransient<Pocs.Database.PocDatabaseProvisioning>().AddTransient<Pocs.Database.PocDatabaseRemoval>();
        return services.AddSingleton<PocProjectPresetGuard>().AddTransient<PocArchiveLimitsSource>()
            .AddTransient<PocImportedPublisher>()
            .AddTransient<ICommandHandler<PocIntakeContext>, PocIntakeHandler>()
            .AddPocScan().AddPocBuild().AddPocGitOps().AddPocRollout().AddPocActs().AddPocLifetime() // 2026-11-23-933dc, 933dd, c81eb, c81ec, c81ed, c81ee
            .AddPocTransfer() // 2026-12-01-bfd2a
            .AddPocTemplateApp() // 2026-12-07-77d3a
            .AddPocPreview() // 2026-12-07-77d3e
            .AddPocChat(); // 2026-12-07-77d3f
    }
}
