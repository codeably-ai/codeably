namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>2026-12-20-7534b: what a connection reaches — an MCP server or a database (2026-12-20-7534d adds mail).</summary>
public static class ConnectionTypes
{
    public const string Mcp = "mcp";
    public const string Database = "database";

    public static IReadOnlyList<string> All { get; } = [Mcp, Database];
}
