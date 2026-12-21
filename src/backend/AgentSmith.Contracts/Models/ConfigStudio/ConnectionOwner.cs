namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-20-7534b: the person a connection belongs to — <see cref="Principal"/> is the same value as a PoC's
/// owner (the sign-in's 'sub'), <see cref="Name"/> what they are called. Only the owner, or a holder of
/// connections.write, gives the connection to a PoC or a project.
/// </summary>
public sealed record ConnectionOwner(string Principal, string Name);
