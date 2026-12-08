using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Builders;

/// <summary>2026-12-07-77d3b: the seeds the EnsurePocDatabase step starts from.</summary>
public sealed class EnsurePocDatabaseContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new EnsurePocDatabaseContext(pipeline, project, PocSeeds.From(pipeline));
}
