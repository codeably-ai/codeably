namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-20-7534c: the agent running this run — its agents: catalog id and its provider, which a connection's
/// approved_agents is checked against.</summary>
public static partial class ContextKeys
{
    public const string AgentId = "AgentId";
    public const string AgentProvider = "AgentProvider";
}
