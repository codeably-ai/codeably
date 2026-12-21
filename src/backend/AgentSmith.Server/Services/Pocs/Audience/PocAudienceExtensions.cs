namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: who views a PoC — its viewers, the privacy notice and the access requests.</summary>
internal static class PocAudienceExtensions
{
    internal static IServiceCollection AddPocAudience(this IServiceCollection services) =>
        services.AddScoped<PocAudienceMakers>().AddScoped<PocAudienceLoader>()
            .AddScoped<PocAudienceReader>().AddScoped<PocViewerCandidates>().AddScoped<PocAudienceChanges>()
            .AddScoped<PocPrivacyConfirmations>().AddScoped<PocAccessRequests>();
}
