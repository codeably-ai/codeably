using AgentSmith.Contracts.Data;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534c: the data layer and its rules. The connectors and the PoC assignments are the persistence
/// layer's (AddDataConnectors); without them nothing is assigned and nothing is read.</summary>
public static class DataLayerExtensions
{
    public static IServiceCollection AddDataLayer(this IServiceCollection services) =>
        services.AddSingleton<DataLayerConfigSource>().AddSingleton<DataAccessRule>().AddSingleton<DataQueryCheck>()
            .AddSingleton<DataRowMask>().AddSingleton<IDataLayer, DataLayer>()
            .AddTransient<Tools.DataReadToolHostFactory>();
}
