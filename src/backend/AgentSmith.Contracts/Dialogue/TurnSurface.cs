namespace AgentSmith.Contracts.Dialogue;

/// <summary>
/// 2026-12-06-9801a: who a design turn's starter talks to it through. <see cref="Person"/> is the dashboard and every
/// chat platform, as before; <see cref="Agent"/> is an agent acting for a person over the MCP talk endpoint, the only
/// caller that presents the server's own surface nonce.
/// </summary>
public enum TurnSurface
{
    Person,
    Agent,
}
