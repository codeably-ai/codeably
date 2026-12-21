using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.PocDatabases;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Extensions;

/// <summary>2026-11-23-933db: the database answers to the PoC questions a run asks — whether its project is a PoC
/// project, and the rows and bytes its intake reads and writes. They replace the no-database defaults.</summary>
public static class PocStoreExtensions
{
    public static IServiceCollection AddPocStores(this IServiceCollection services) =>
        services.AddSingleton<IPocProjects, DbPocProjects>().AddSingleton<IPocIntakeStore, DbPocIntakeStore>()
            .AddSingleton<IPocScanStore, DbPocScanStore>().AddSingleton<IPocBuildStore, DbPocBuildStore>() // 933dc, 933dd
            .AddSingleton<IPocVariableStore, DbPocVariableStore>() // 933dg
            .AddSingleton<IPocGitOpsStore, DbPocGitOpsStore>().AddSingleton<IPocRolloutStore, DbPocRolloutStore>() // c81eb, c81ec
            .AddSingleton<IPocActStore, DbPocActStore>() // c81ed
            .AddSingleton<IPocLifetimeStore, DbPocLifetimeStore>().AddSingleton<IPocUploadPurgeStore, DbPocUploadPurgeStore>() // c81ee
            .AddSingleton<IPocRemovalStore, DbPocRemovalStore>() // 2026-12-02-765fb
            .AddSingleton<IPocPreviewStore, DbPocPreviewStore>() // 2026-12-07-77d3e
            .AddSingleton<IPocChatStore, DbPocChatStore>() // 2026-12-07-77d3f
            .AddSingleton<IPocAudienceStore, DbPocAudienceStore>() // 2026-12-20-7534e
            .AddSingleton<IPocDatabaseProvisioner, SqlServerPocDatabaseProvisioner>() // 2026-12-07-77d3b
            .AddSingleton<IPocDatabaseProvisioner, PostgresPocDatabaseProvisioner>()
            .AddDataConnectors(); // 2026-12-20-7534c
}
