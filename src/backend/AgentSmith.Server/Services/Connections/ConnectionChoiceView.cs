namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: one connection as an assignment picker shows it — never its secret name nor its address.
/// <see cref="Assigned"/>: the PoC or project holds it; <see cref="Assignable"/>: the caller may give it (its owner, or
/// connections.write). A delegated one waits for delegated runs (2026-12-20-7534d).
/// </summary>
public sealed record ConnectionChoiceView(
    string Name, string Type, string Mode, string? Description, string? Environment, string? Owner, bool Assigned, bool Assignable);
