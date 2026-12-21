using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>2026-12-20-7534h: the closing step reads only the run's pipeline.</summary>
public sealed class CollectInvestigationFindingContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new CollectInvestigationFindingContext(pipeline);
}
