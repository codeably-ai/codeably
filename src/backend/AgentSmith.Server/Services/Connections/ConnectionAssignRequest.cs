namespace AgentSmith.Server.Services.Connections;

/// <summary>2026-12-20-7534b: the connections a PoC or a project should hold from now on — the whole list.</summary>
public sealed record ConnectionAssignRequest(IReadOnlyList<string>? Connections);
