namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the PoC sign-in broker — the code and exchange routes' work, the admission and the mode.</summary>
internal static class PocSignInExtensions
{
    internal static IServiceCollection AddPocSignIn(this IServiceCollection services) =>
        services.AddSingleton<AgentSmith.Contracts.Pocs.IPocSignInAdmission, PocSignInAdmission>()
            .AddSingleton<PocSignInReturns>().AddSingleton<PocSignInCodeHashes>().AddScoped<PocSignInPerson>()
            .AddScoped<PocSignInRequestCheck>().AddSingleton<PocGuardCredentials>()
            .AddScoped<PocSignInCodes>().AddScoped<PocSignInExchange>().AddScoped<PocSignInModeChange>();
}
