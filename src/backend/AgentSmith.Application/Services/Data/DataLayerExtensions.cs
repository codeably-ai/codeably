using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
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
            .AddSingleton<MailScopeFingerprint>().AddSingleton<DataSourceCalls>() // 2026-12-21-09b1a
            .AddSingleton<DataAccessRecorder>() // 2026-12-20-7534f; the database log replaces the refusing default
            .AddDataAccessLogDefault()
            .AddDelegatedDefault() // 2026-12-20-7534d
            .AddTransient<Tools.DataReadToolHostFactory>()
            .AddSingleton<Connections.ConnectionSelection>().AddTransient<Connections.ConnectionTrail>() // 2026-12-20-7534g
            .AddTransient<Connections.ConnectionToolHostFactory>();

    // 2026-12-20-7534d: the server's database-backed grants replace these; elsewhere a delegated connection serves no one.
    private static IServiceCollection AddDelegatedDefault(this IServiceCollection services)
    {
        services.TryAddSingleton<NoDelegatedGrants>();
        services.TryAddSingleton<IDelegatedAccess>(sp => sp.GetRequiredService<NoDelegatedGrants>());
        services.TryAddSingleton<IDelegatedTokens>(sp => sp.GetRequiredService<NoDelegatedGrants>());
        services.TryAddSingleton<NoTechnicalMail>(); // 2026-12-21-09b1a; the server's check and stores replace these
        services.TryAddSingleton(sp => new DelegatedConnectionCheck(sp.GetService<TokenAuthorityConfig>() ?? new TokenAuthorityConfig()));
        services.TryAddSingleton<IConnectionScopeTests>(sp => sp.GetRequiredService<NoTechnicalMail>());
        services.TryAddSingleton<IMailAppTokens>(sp => sp.GetRequiredService<NoTechnicalMail>());
        return services;
    }

    private static IServiceCollection AddDataAccessLogDefault(this IServiceCollection services)
    {
        services.TryAddSingleton<IDataAccessLog, NoDataAccessLog>();
        services.TryAddSingleton<IMcpConnections, Connections.NoMcpConnections>(); // 2026-12-20-7534g
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
