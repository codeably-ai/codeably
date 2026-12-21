using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-11-23-933dd: context for the PocTargetInstall step — the target the server seeded under
/// ContextKeys.PocTargetName, null when none was. 2026-12-21-0b32: and whether the run adopts codeably's guarded chart
/// (ContextKeys.PocTargetAdopt).</summary>
public sealed record PocTargetInstallContext(PipelineContext Pipeline, string? Target, bool Adopt = false) : ICommandContext;
