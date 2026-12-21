using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Data;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Extensions;

/// <summary>2026-12-20-7534c: the database connector of the data layer, its two dialects, and the PoC assignments the layer
/// checks an app's and a PoC agent's reads against.</summary>
public static class DataConnectorExtensions
{
    public static IServiceCollection AddDataConnectors(this IServiceCollection services) =>
        services.AddSingleton<IDataSqlDialect, SqlServerDataDialect>().AddSingleton<IDataSqlDialect, PostgresDataDialect>()
            .AddSingleton<DataSqlValues>().AddSingleton<DataSqlCompiler>().AddSingleton<DataSqlReader>()
            .AddSingleton<IDataConnector, DatabaseDataConnector>()
            .AddSingleton<IAssignedConnections, DbAssignedConnections>();
}
