namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534e: a technical connection assigned to a PoC, as its audience is checked against it — its name, its frame
/// (<see cref="MaxPeople"/>: how many people its data may reach; <see cref="Note"/>: what its owner wrote about who may see
/// it) and <see cref="Disclosure"/>, the text of the slice and masked columns the PoC is shown, which a privacy confirmation
/// covers. 2026-12-20-7534b supplies the real ones.
/// </summary>
public sealed record PocConnectionFrame(string Name, int? MaxPeople, string? Note, string Disclosure);
