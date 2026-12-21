using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-10-15-4a4db: the project scope of the routes, registered with the caller identity it reads —
/// unconditionally, so the route table enumerates without an authority. The middleware itself is put in
/// the pipeline only by an enforcing installation.
/// </summary>
internal static class ProjectScopeExtensions
{
    internal static IServiceCollection AddProjectScope(this IServiceCollection services)
    {
        services.TryAddTransient<TicketProjects>();
        services.AddSingleton<ProjectAccess>();
        services.AddSingleton<CallerProjectScope>().AddSingleton<ProjectScopedCatalog>(); // 2026-10-15-4a4dd
        services.AddScoped<ResourceProjectReader>();
        services.AddScoped<ProjectSourceResolver>().AddScoped<PocRouteAccess>(); // 2026-12-01-9351b
        services.AddScoped<DialogMessageScope>();
        // 2026-11-23-933da: the pocs switch, the act rule and the list.
        services.AddTransient<PocsGate>().AddSingleton<PocActAccess>().AddScoped<PocVisibility>().AddScoped<PocListReader>().AddScoped<Services.Pocs.Templates.PocInstallationTemplates>() /* 2026-12-09-06d8 */.AddSingleton<Services.Pocs.Images.PocImageRules>()
            .AddScoped<Services.Pocs.Lifetime.PocLifetimeViews>() // 2026-11-23-c81ee: the list's lifetime fields
            .AddScoped<Services.Pocs.Makers.PocMakerCandidates>() // 2026-12-01-9351b; PocMakerChanges joins the imports (2026-12-02-d5fb: it provisions a project)
            .AddScoped<Contracts.IPocViewerPrincipals, Services.Pocs.Audience.PocViewerPrincipals>(); // 2026-12-20-7534e: the candidates leave out viewers
        // 2026-12-20-7534b: the connection catalogue's grants, picker, holds and assignments.
        services.AddSingleton<Services.Connections.IConnectionGrants, Services.Connections.ConnectionGrants>()
            .AddScoped<Services.Connections.ConnectionChoices>().AddScoped<Services.Connections.ProjectConnectionAssignment>()
            .AddScoped<Services.Connections.PocConnectionAssignment>().AddScoped<Services.Connections.ConnectionChangeChecks>();
        services.Replace(ServiceDescriptor.Singleton<AgentSmith.Contracts.Pocs.IPocConnectionFrames, Services.Connections.PocConnectionFrames>()); // 7534e on 7534b
        services.AddSingleton<Services.Data.ConnectionSchemaReader>().AddSingleton<Services.Data.ConnectionToolsReader>(); // + 7534g // 2026-12-20-7534c; DataAppCaller joins the sign-in set, beside the admission it asks
        return services;
    }
}
