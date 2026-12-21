using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>2026-12-20-7534h: the investigate run's closing step and the design turn's investigate tool.</summary>
public static class InvestigationRegistrations
{
    public static IServiceCollection AddInvestigation(this IServiceCollection services) =>
        services.AddTransient<ICommandHandler<CollectInvestigationFindingContext>, CollectInvestigationFindingHandler>()
            .AddTransient<InvestigateToolFactory>();
}
