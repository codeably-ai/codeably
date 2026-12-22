using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Services.Delegated;
using AgentSmith.Infrastructure.Services.Providers.Source;
using AgentSmith.Server.Services.Connections.Mail;
using AgentSmith.Server.Services.Connections.Requests;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-20-7534d: delegated connections — the check, the Entra exchange, the grants and their tokens (replacing
/// the data layer's refusing default), the consents, Your connections and the Graph mail connector on the data layer's seam.
/// 2026-12-21-09b1a: and technical mail's app-only tokens and scope Test.</summary>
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
            .AddSingleton<GraphMailFilter>().AddSingleton<GraphMailRows>().AddSingleton<IDataConnector, GraphMailConnector>()
            .AddTechnicalMail();
    }

    // 2026-12-21-09b1a: technical mail — the app-only token (replacing the data layer's refusing default) and the scope Test.
    private static IServiceCollection AddTechnicalMail(this IServiceCollection services)
    {
        services.AddHttpClient(nameof(EntraPrincipalTokens));
        return services.AddSingleton(sp => new EntraPrincipalTokens(Client(sp, nameof(EntraPrincipalTokens)), sp.GetService<TimeProvider>() ?? TimeProvider.System))
            .AddSingleton<MailAppTokens>().AddSingleton<IMailAppTokens>(sp => sp.GetRequiredService<MailAppTokens>())
            .AddSingleton<MailScopeRead>().AddSingleton<MailScopeTest>().AddSingleton<MailScopeTestRoute>()
            .AddConnectionRequests();
    }

    // 2026-12-21-09b1b: mailbox access requests — the admin's steps, filing, the inbox and the logged refusal they rest on.
    private static IServiceCollection AddConnectionRequests(this IServiceCollection services) =>
        services.AddSingleton<ConnectionRequestSteps>().AddScoped<MailboxRefusals>().AddScoped<ConnectionRequestFiling>()
            .AddScoped<ConnectionRequestInbox>();

    private static HttpClient Client(IServiceProvider services, string name) =>
        services.GetRequiredService<IHttpClientFactory>().CreateClient(name);
}
