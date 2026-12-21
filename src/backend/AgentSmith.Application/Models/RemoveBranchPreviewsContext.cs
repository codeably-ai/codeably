using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-21-5fc2: the project whose ticket branch previews the branch-cleanup run looks at — its tracker for the
/// close marks, its repositories for the branches still there.</summary>
public sealed record RemoveBranchPreviewsContext(ResolvedProject Project, PipelineContext Pipeline) : ICommandContext;
