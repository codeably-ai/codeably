using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: the preview app's steps and the services the server's routes and sleeper use; without a
/// database no Poc row exists. The seal step writes secrets through SecretWrite, so it is registered with the other
/// writers in AdminPipelineExtensions.</summary>
public static class PocPreviewExtensions
{
    public static IServiceCollection AddPocPreview(this IServiceCollection services)
    {
        services.TryAddSingleton<IPocPreviewStore, NoPocPreviewStore>();
        services.TryAddSingleton(TimeProvider.System);
        return services.AddTransient<PocPreviewTemplate>().AddTransient<PocPreviewChartFiles>().AddSingleton<PocPreviewFile>().AddTransient<PocPreviewPlace>()
            .AddTransient<PocPreviewFrame>().AddTransient<PocPreviewImage>().AddTransient<PocPreviewPlanner>().AddTransient<PocPreviewRun>()
            .AddTransient<PocPreviewFailure>().AddSingleton<PocPreviewEnv>().AddTransient<PocVariablesStamp>().AddTransient<PocPreviewAppSecrets>() // 666cd
            .AddTransient<PocPreviewCommit>()
            .AddTransient<PocPreviewFollow>().AddTransient<PocPreviewRemoval>().AddSingleton<PocPreviewTar>().AddTransient<PocPreviewSync>().AddSingleton<PocPreviewViewToken>()
            .AddTransient<ICommandHandler<PocPreviewRenderContext>, PocPreviewRenderHandler>()
            .AddTransient<ICommandHandler<PocPreviewCommitContext>, PocPreviewCommitHandler>()
            .AddTransient<ICommandHandler<PocPreviewFollowContext>, PocPreviewFollowHandler>()
            .AddTransient<ICommandHandler<PocPreviewSyncContext>, PocPreviewSyncHandler>();
    }
}
