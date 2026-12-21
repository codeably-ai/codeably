namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// Raw YAML shape for one entry inside the top-level <c>mcp_servers:</c> catalog.
/// The config studio owns this catalog; the loader binds it so it survives an
/// export round-trip. <c>Auth</c> holds a secret NAME, never a value.
/// 2026-12-20-7534b: a typed, read-only connection — every field it grew is optional, so an entry
/// written before reads as an MCP server used technically.
/// </summary>
public sealed class RawMcpServerEntry
{
    public string Transport { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string? Auth { get; set; }
    public string? Type { get; set; }
    public string? Mode { get; set; }
    public RawConnectionOwner? Owner { get; set; }
    public RawConnectionFrame? Frame { get; set; }
    public List<string> ApprovedAgents { get; set; } = [];
    public string? Description { get; set; }
    public string? Environment { get; set; }

    /// <summary>2026-12-20-7534c: a database connection's provider, slice and per-call agent row limit.</summary>
    public string? Provider { get; set; }
    public List<RawConnectionSliceTable> Slice { get; set; } = [];
    public int? AgentRowLimit { get; set; }

    /// <summary>2026-12-20-7534d: a mail connection's client id (on-behalf-of), mailbox (empty: own) and folders (the slice).</summary>
    public string? ClientId { get; set; }
    public string? Mailbox { get; set; }
    public List<string> Folders { get; set; } = [];
    /// <summary>2026-12-20-7534g: an MCP connection's tools a run may call; empty offers none.</summary>
    public List<string> Tools { get; set; } = [];
    /// <summary>2026-12-21-428a: the header an MCP connection's secret is sent in, raw; absent: Authorization: Bearer.</summary>
    public string? AuthHeader { get; set; }
    /// <summary>2026-12-21-09b1a: a technical mail connection's mailbox outside its Exchange scope, which its Test expects refused.</summary>
    public string? ProbeMailbox { get; set; }
}
