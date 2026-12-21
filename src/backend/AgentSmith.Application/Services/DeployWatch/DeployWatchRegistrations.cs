using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.DeployWatch;

/// <summary>2026-12-20-7534i: the deploy-watch run's two steps.</summary>
public static class DeployWatchRegistrations
{
    public static IServiceCollection AddDeployWatch(this IServiceCollection services) =>
        services.AddTransient<ICommandHandler<DeployWatchChangesContext>, DeployWatchChangesHandler>()
            .AddTransient<ICommandHandler<CollectDeployWatchFindingContext>, CollectDeployWatchFindingHandler>();
}

/// <summary>2026-12-20-7534i: both steps read only the run's pipeline.</summary>
public sealed class DeployWatchChangesContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new DeployWatchChangesContext(pipeline);
}

/// <inheritdoc cref="DeployWatchChangesContextBuilder"/>
public sealed class CollectDeployWatchFindingContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new CollectDeployWatchFindingContext(pipeline);
}
