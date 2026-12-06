namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-06-6e96a: one stored edge of the config reference graph — the entity <see cref="FromType"/>/<see cref="FromId"/>
/// references <see cref="ToType"/>/<see cref="ToId"/>. The types are spelled as stored (the ConfigDocTypes keys).
/// </summary>
public sealed record ConfigReference(string FromType, string FromId, string ToType, string ToId);
