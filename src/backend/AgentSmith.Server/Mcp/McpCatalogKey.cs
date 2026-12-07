namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: endpoint metadata naming the catalog an MCP endpoint serves; the tool definitions of that catalog
/// are registered under the same key, so an endpoint added later (/api/mcp/admin) names its own.
/// </summary>
internal sealed record McpCatalogKey(string Name)
{
    internal const string Operator = "operator";
    internal const string Admin = "admin"; // 2026-11-29-c7c2e
    internal const string WorkItOut = "work-it-out"; // 2026-12-06-9801c
}
