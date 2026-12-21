using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Builders;

/// <summary>2026-12-20-7534a: the seeds the EnsurePocSignIn step starts from.</summary>
public sealed class EnsurePocSignInContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new EnsurePocSignInContext(pipeline, project, PocSeeds.From(pipeline));
}
