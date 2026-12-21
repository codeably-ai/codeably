namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-20-7534b: what a person applying configuration holds over the connection catalogue — their principal, which
/// the owner rule compares with a connection's owner, and whether they hold connections.write.
/// </summary>
public sealed record ConnectionGrant(string Principal, bool MayWrite);
