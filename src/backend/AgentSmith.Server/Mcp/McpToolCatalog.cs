namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: the tools one MCP endpoint offers, in registration order. 2026-12-06-9801c: the tools that
/// answer a call themselves, and the <see cref="Instructions"/> its server sends at initialize, when it sends any.</summary>
internal sealed class McpToolCatalog(
    IEnumerable<IMcpToolDefinition> definitions, IEnumerable<IMcpToolHandler>? handlers = null, string? instructions = null)
{
    private readonly IMcpToolHandler[] _handlers = [.. handlers ?? []];

    public IReadOnlyList<McpTool> Tools { get; } = [.. definitions.Select(d => d.Tool)];

    public string? Instructions { get; } = instructions;

    public McpTool? Find(string name) => Tools.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.Ordinal));

    /// <summary>The handler of this tool when it answers a call itself; null for a tool bound to one route per value.</summary>
    public IMcpToolHandler? HandlerOf(string name) =>
        _handlers.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.Ordinal));
}
