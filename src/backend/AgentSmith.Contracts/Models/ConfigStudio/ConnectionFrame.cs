namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-20-7534b: who may be shown a connection's data, in persons only — at most <see cref="MaxPeople"/>
/// (null: no number) and a free <see cref="Note"/> for the people choosing an audience. Stored here, enforced by
/// the PoC audience (2026-12-20-7534e).
/// </summary>
public sealed record ConnectionFrame(int? MaxPeople, string? Note);
