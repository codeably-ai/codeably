namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>2026-12-20-7534b: what a connection reaches — an MCP server or a database; 2026-12-20-7534d: or a mailbox, read
/// through Microsoft Graph with the person's own access (delegated only).</summary>
public static class ConnectionTypes
{
    public const string Mcp = "mcp";
    public const string Database = "database";
    public const string Mail = "mail";

    public static IReadOnlyList<string> All { get; } = [Mcp, Database, Mail];
}
