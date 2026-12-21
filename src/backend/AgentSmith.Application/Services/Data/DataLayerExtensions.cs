using AgentSmith.Contracts.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534c: the data layer and its rules. The connectors and the PoC assignments are the persistence
/// layer's (AddDataConnectors); without them nothing is assigned and nothing is read.</summary>
public static class DataLayerExtensions
{
    public static IServiceCollection AddDataLayer(this IServiceCollection services) =>
        services.AddSingleton<DataLayerConfigSource>().AddSingleton<DataAccessRule>().AddSingleton<DataQueryCheck>()
            .AddSingleton<DataRowMask>().AddSingleton<IDataLayer, DataLayer>()
            .AddSingleton<DataAccessRecorder>() // 2026-12-20-7534f; the database log replaces the refusing default
            .AddDataAccessLogDefault()
            .AddTransient<Tools.DataReadToolHostFactory>()
            .AddSingleton<Connections.ConnectionSelection>().AddTransient<Connections.ConnectionTrail>() // 2026-12-20-7534g
            .AddTransient<Connections.ConnectionToolHostFactory>();

    private static IServiceCollection AddDataAccessLogDefault(this IServiceCollection services)
    {
        services.TryAddSingleton<IDataAccessLog, NoDataAccessLog>();
        services.TryAddSingleton<IMcpConnections, Connections.NoMcpConnections>(); // 2026-12-20-7534g
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
