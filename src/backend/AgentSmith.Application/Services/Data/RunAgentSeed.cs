using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534c: puts the run's agent — its catalog id (the pipeline entry's, else the project's) and its
/// provider — on the pipeline, where a data read names it to the connection's approved_agents.</summary>
public static class RunAgentSeed
{
    public static void Apply(PipelineContext pipeline, ResolvedPipelineConfig resolved)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(resolved);
        if (resolved.AgentName is { } id) pipeline.Set(ContextKeys.AgentId, id);
        if (!string.IsNullOrWhiteSpace(resolved.Agent.Type)) pipeline.Set(ContextKeys.AgentProvider, resolved.Agent.Type);
    }

    /// <summary>The data caller of an agent in this pipeline's run.</summary>
    public static Contracts.Data.DataCaller Caller(PipelineContext pipeline, long? pocId)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        return Contracts.Data.DataCaller.Agent(Text(pipeline, ContextKeys.RunId), pocId, Text(pipeline, ContextKeys.ProjectName),
            Text(pipeline, ContextKeys.AgentId), Text(pipeline, ContextKeys.AgentProvider));
    }

    private static string? Text(PipelineContext pipeline, string key) =>
        pipeline.TryGet<string>(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
}
