using AgentSmith.Server.Services.Config.Overview;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>2026-12-06-6e96a: the config overview's readers — one per section and the reader composing them by grant.</summary>
internal static class ConfigOverviewExtensions
{
    internal static IServiceCollection AddConfigOverview(this IServiceCollection services) => services
        .AddScoped<IConnectionDiscoveryOverviewReader, ConnectionDiscoveryOverviewReader>()
        .AddScoped<IProjectActivityReader, ProjectActivityReader>()
        .AddScoped<IAgentRunsInUseReader, AgentRunsInUseReader>()
        .AddScoped<IPocOverviewReader, PocOverviewReader>()
        .AddScoped<ISecretOverviewReader, SecretOverviewReader>()
        .AddScoped<IConfigOverviewReader, ConfigOverviewReader>();
}
