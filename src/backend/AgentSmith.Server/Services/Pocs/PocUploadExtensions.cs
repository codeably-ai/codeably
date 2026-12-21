using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Pocs;

/// <summary>2026-11-23-933db: the PoC upload and import services, the run gate and the prefix findings.</summary>
internal static class PocUploadExtensions
{
    internal static IServiceCollection AddPocImports(this IServiceCollection services) =>
        SignIn.PocSignInExtensions.AddPocSignIn(services) /* 2026-12-20-7534a */.AddSingleton<PocUploadBody>().AddScoped<PocUploadStore>().AddScoped<PocIdentity>().AddScoped<PocUploadAdmission>()
            .AddScoped<PocProjectProvisioner>().AddScoped<PocRunGate>().AddScoped<Makers.PocOwnerProject>().AddScoped<Makers.PocMakerChanges>() /* 2026-12-02-d5fb */.AddScoped<PocImportChoice>().AddScoped<PocImportLauncher>().AddScoped<PocAddressCheck>().AddScoped<Naming.PocAddressChange>()
            .AddSingleton<PocPrefixFindings>().AddSingleton<PocSandboxFinding>()
            .AddSingleton<Revisions.PocOverruleRule>().AddScoped<Revisions.PocRevisionReader>().AddScoped<Revisions.PocRevisionArchive>() /* 2026-12-15-1de8d */.AddScoped<Rollouts.PocRolloutReader>().AddScoped<Revisions.PocOverruleLauncher>().AddScoped<Revisions.PocRetryRule>().AddScoped<Revisions.PocRetryLauncher>() /* 2026-12-01-7adeb */.AddScoped<Publish.PocPublishLauncher>() /* 2026-12-07-77d3c */
            .AddScoped<Targets.PocTargetInstallLauncher>() // 2026-11-23-933dd
            .AddScoped<Variables.PocVariableLauncher>().AddScoped<Variables.PocVariableReader>() // 2026-11-23-933dg
            .AddScoped<Acts.PocActLauncher>().AddScoped<Detail.PocDetailReader>().AddScoped<Variables.PocVariableApply>().AddScoped<Detail.PocActHistory>().AddScoped<Revisions.PocScanFactsReader>().AddScoped<Revisions.PocScanFactRule>() // 2026-11-23-c81ed, 2026-12-02-8d8d
            .AddScoped<Lifetime.PocExpiry>().AddScoped<Lifetime.PocReminderSeen>() // 2026-11-23-c81ee
            .AddScoped<Lifetime.PocExtendLauncher>().AddScoped<Lifetime.PocLifetimePass>()
            .AddScoped<Preview.PocPreviewGate>().AddScoped<Preview.PocPreviewWakeLauncher>().AddScoped<Preview.PocPreviewUrls>().AddScoped<Preview.PocPreviewSleeper>() // 2026-12-07-77d3e
            .AddScoped<Previews.TicketPreviewPlaces>().AddScoped<Previews.TicketPreviewLauncher>().AddScoped<Previews.TicketPreviewUrls>() // 2026-12-20-7534j
            .AddSingleton<Chat.PocChatPosters>().AddScoped<Chat.PocChatClaims>().AddScoped<Chat.PocChatAdmission>().AddScoped<Chat.IPocConversationReach>(sp => sp.GetRequiredService<Chat.PocChatAdmission>()).AddScoped<Chat.PocChatOpening>().AddScoped<Chat.PocOpenChats>().AddScoped<Chat.PocChatDiscard>() // 2026-12-07-77d3f, 2026-12-10-8f86
            .AddScoped<AgentSmith.Contracts.Pocs.IPocShaper, Chat.PocShaper>().AddScoped<AgentSmith.Contracts.Pocs.IPocPreviewWakes, Chat.PocPreviewWakes>()
            .AddScoped<Transfer.PocTransferAccess>().AddScoped<Transfer.PocTransferTargets>().AddScoped<Transfer.PocTransferConversation>() // 2026-12-01-bfd2a
            .AddSingleton<Transfer.PocTransferBrief>().AddScoped<Transfer.PocTransferBriefing>().AddScoped<Transfer.PocTransferRun>().AddScoped<Transfer.PocTransferLauncher>()
            .AddSingleton<Targets.SealingCertificateFetch>()
            .AddHttpClient(Targets.SealingCertificateFetch.ClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false }).Services;
}
