using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-06-d153d: context for the CollectFrontDeskReply step.</summary>
public sealed record CollectFrontDeskReplyContext(PipelineContext Pipeline) : ICommandContext;
