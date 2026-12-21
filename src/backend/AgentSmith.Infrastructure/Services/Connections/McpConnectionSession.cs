using System.Text;
using AgentSmith.Contracts.Data;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Infrastructure.Services.Connections;

/// <summary>2026-12-20-7534g: one open MCP session; a call's text blocks joined, a server-reported error thrown as
/// <see cref="DataSourceException"/> with the server's own text.</summary>
internal sealed class McpConnectionSession(string connection, McpClient client) : IMcpConnectionSession
{
    public async Task<IReadOnlyList<ConnectionToolInfo>> ListToolsAsync(CancellationToken ct)
    {
        var tools = await Guard(() => client.ListToolsAsync(cancellationToken: ct).AsTask());
        return [.. tools.Select(t => new ConnectionToolInfo(t.Name, t.Description, t.JsonSchema, t.ProtocolTool.Annotations?.ReadOnlyHint))];
    }

    public async Task<string> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken ct)
    {
        var result = await Guard(() => client.CallToolAsync(tool, arguments, cancellationToken: ct).AsTask());
        var text = Text(result);
        return result.IsError == true ? throw new DataSourceException($"Connection '{connection}' tool '{tool}' answered an error: {text}") : text;
    }

    public ValueTask DisposeAsync() => client.DisposeAsync();

    private static string Text(CallToolResult result)
    {
        var text = new StringBuilder();
        foreach (var block in result.Content)
            text.AppendLine(block is TextContentBlock t ? t.Text : $"[{block.Type} content]");
        if (text.Length == 0 && result.StructuredContent is { } structured) text.Append(structured.GetRawText());
        return text.ToString().TrimEnd();
    }

    private async Task<T> Guard<T>(Func<Task<T>> call)
    {
        try { return await call(); }
        catch (Exception ex) when (ex is not OperationCanceledException and not DataSourceException)
        {
            throw new DataSourceException($"Connection '{connection}' did not answer ({ex.GetType().Name}).", ex);
        }
    }
}
