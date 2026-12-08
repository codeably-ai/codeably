using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a PoC conversation's build sandbox for one turn — its hold key, its conversation and the
/// sandbox itself.</summary>
public sealed record PocBuildSandbox(string Key, string ConversationId, ISandbox Sandbox);
