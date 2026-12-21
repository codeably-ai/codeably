namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: who reads — an agent, whose answer goes into a model's context, or a PoC app, whose answer
/// goes to a signed-in person and no model.</summary>
public enum DataCallerKind
{
    Agent,
    App,
}
