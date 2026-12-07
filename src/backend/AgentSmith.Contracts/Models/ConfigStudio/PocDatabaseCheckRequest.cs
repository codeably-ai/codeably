using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>2026-12-07-77d3b: the studio's Test of a PoC target's unsaved database block — the target's name (named in the
/// block's problems) and the block.</summary>
public sealed record PocDatabaseCheckRequest(string Target, PocDatabaseConfig Database);
