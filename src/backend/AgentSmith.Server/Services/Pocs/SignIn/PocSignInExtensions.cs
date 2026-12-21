using AgentSmith.Server.Services.Connections.Delegated;
using AgentSmith.Server.Services.Pocs.Audience;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the PoC sign-in broker — the code and exchange routes' work, the admission (2026-12-20-7534e: the audience's) and the mode.</summary>
internal static class PocSignInExtensions
{
    internal static IServiceCollection AddPocSignIn(this IServiceCollection services) =>
        services.AddSingleton<AgentSmith.Contracts.Pocs.IPocSignInAdmission, Audience.PocAudienceAdmission>() // 2026-12-20-7534e
            .AddSingleton<PocSignInReturns>().AddSingleton<PocSignInCodeHashes>().AddScoped<PocSignInPerson>()
            .AddScoped<PocSignInRequestCheck>().AddSingleton<PocGuardCredentials>()
            .AddScoped<PocSignInCodes>().AddScoped<PocSignInExchange>().AddScoped<PocSignInModeChange>()
            .AddSingleton<Data.DataAppCaller>() // 2026-12-20-7534c
            .AddScoped<Data.DataAccessLogPage>() // 2026-12-20-7534f
            .AddDelegatedConnections() // 2026-12-20-7534d
            .AddPocAudience();
}
