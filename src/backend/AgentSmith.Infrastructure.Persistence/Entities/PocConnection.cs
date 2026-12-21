namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534b: a connection given to a PoC — the catalog name of an <c>mcp_servers:</c> entry, who gave it (by name)
/// and when (UTC ticks). A PoC is not a config entity, so its assignments are a child table, like its co-makers.
/// </summary>
public sealed class PocConnection : EntityBase
{
    public long Id { get; set; }

    public long PocId { get; set; }

    /// <summary>The connection's catalog name, as the assignment named it.</summary>
    public string Connection { get; set; } = string.Empty;

    public string AssignedBy { get; set; } = string.Empty;

    public long AssignedAtTicks { get; set; }
}
