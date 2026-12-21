using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Services.Delegated;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-20-7534d: delegated connections — the check, the Entra exchange, the grants and their tokens (replacing
/// the data layer's refusing default), the consents, Your connections and the Graph mail connector on the data layer's seam.</summary>
internal static class DelegatedConnectionExtensions
{
    internal static IServiceCollection AddDelegatedConnections(this IServiceCollection services)
    {
        services.AddHttpClient(nameof(EntraDelegatedTokens));
        services.AddHttpClient(nameof(GraphMailClient));
        return services.AddSingleton<DelegatedConnectionCheck>().AddSingleton<DelegatedEntraClients>().AddSingleton<DelegatedGrantStore>()
            .AddSingleton(sp => new EntraDelegatedTokens(Client(sp, nameof(EntraDelegatedTokens)), sp.GetRequiredService<ILogger<EntraDelegatedTokens>>()))
            .AddSingleton(sp => new GraphMailClient(Client(sp, nameof(GraphMailClient)), sp.GetRequiredService<ILogger<GraphMailClient>>()))
            .AddSingleton<DelegatedTokens>().AddSingleton<IDelegatedTokens>(sp => sp.GetRequiredService<DelegatedTokens>())
            .AddSingleton<DelegatedGrantWriter>().AddSingleton<DelegatedConsentWriter>().AddSingleton<DelegatedConnectionList>()
            .AddSingleton<PocConsentPrompts>()
            .AddSingleton<GraphMailFilter>().AddSingleton<GraphMailRows>().AddSingleton<IDataConnector, GraphMailConnector>();
    }

    private static HttpClient Client(IServiceProvider services, string name) =>
        services.GetRequiredService<IHttpClientFactory>().CreateClient(name);
}
