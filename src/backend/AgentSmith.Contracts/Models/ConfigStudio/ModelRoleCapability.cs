namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// One model-routing role the agent form renders as a fixed row (not free text).
/// <see cref="Key"/> is the wire key the studio agent's <c>models</c> map uses (the
/// camelCased TaskType). Primary is required; every <see cref="Optional"/> role may be
/// left unset and inherits. <see cref="NeedsStrong"/> roles decide structure, so a
/// catalog entry marked fast on one of them is reported. 2026-12-09-d143b: <see cref="Uses"/> is what the code runs
/// on the role, read from ModelRoleUses.
/// </summary>
public sealed record ModelRoleCapability(string Key, bool Optional, bool NeedsStrong, IReadOnlyList<ModelRoleUseCapability> Uses);

/// <summary>2026-12-09-d143b: one use of a role — its stable id (the dashboard's translation key) and English label.</summary>
public sealed record ModelRoleUseCapability(string Id, string Label);
