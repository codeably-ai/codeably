using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a PoC conversation's steps and services; the server registers the shaper, the wakes and the
/// conversation store over the defaults.</summary>
public static class PocChatExtensions
{
    public static IServiceCollection AddPocChat(this IServiceCollection services)
    {
        services.TryAddScoped<IPocShaper, NoPocShaper>();
        services.TryAddScoped<IPocPreviewWakes, NoPocPreviewWakes>();
        services.TryAddSingleton<IPocChatStore, NoPocChatStore>();
        return services.AddTransient<IPocBuildSandboxes, PocBuildSandboxes>().AddSingleton<PocBuildManifest>().AddSingleton<PocChangeCheck>()
            .AddTransient<PocBuildBranchWrite>().AddTransient<PocBuildCheckout>().AddTransient<PocBuildUploads>().AddTransient<PocBuildPublisher>()
            .AddTransient<PocBuildSeed>().AddTransient<PocBuildSurface>().AddTransient<PocChatRemoval>()
            .AddTransient<ICommandHandler<PocBuildCheckoutContext>, PocBuildCheckoutHandler>()
            .AddTransient<ICommandHandler<PocBuildPublishChangesContext>, PocBuildPublishChangesHandler>();
    }
}
