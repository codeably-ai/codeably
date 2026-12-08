namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-07-77d3b: the shared database a PoC target's PoCs keep their data in.</summary>
public sealed partial class PocTargetConfig
{
    /// <summary>The target's one database; null lets no PoC on it ask for one.</summary>
    public PocDatabaseConfig? Database { get; set; }
}
