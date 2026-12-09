using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>2026-12-07-77d3a: the template app's files, its ZIP and the release's dev images.</summary>
public static class PocTemplateAppExtensions
{
    public static IServiceCollection AddPocTemplateApp(this IServiceCollection services) =>
        services.AddSingleton<PocTemplateAppFiles>().AddSingleton<PocTemplateAppZip>().AddSingleton<PocTemplateDevImages>()
            .AddSingleton<PocInstallationTemplateFiles>(); // 2026-12-09-06d8
}
