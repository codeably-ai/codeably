using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Models;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: a chat act as an operator MCP tool call, made by <see cref="McpToolCaller"/> for the person with a
/// chat act assertion. A 403 with no body is the ownership refusal of the messages route; any other refusal carries the
/// route's own words. 2026-12-06-d153d: the front desk's reads go the same way, limited to the tools labelled Read
/// whose every route is a GET and that the person's sign-in may use.
/// </summary>
internal sealed class McpChatToolCalls(
    McpToolCaller caller, [FromKeyedServices(McpCatalogKey.Operator)] McpToolCatalog catalog,
    McpToolVisibility visibility, McpToolSchema schema) : IChatToolCalls
{
    public bool IsAvailable => true;

    public async Task<ChatToolAnswer> CallAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, string?> arguments, CancellationToken ct)
    {
        var request = new CallToolRequestParams
        {
            Name = tool,
            Arguments = arguments.Where(a => a.Value is not null)
                .ToDictionary(a => a.Key, a => JsonSerializer.SerializeToElement(a.Value)),
        };
        var answer = await caller.CallAsAsync(person, catalog, request, ct);
        if (answer.IsSuccess) return ChatToolAnswer.Done;
        return answer is { Status: StatusCodes.Status403Forbidden, Body.Length: 0 }
            ? new ChatToolAnswer(ChatToolOutcome.NotOwner)
            : new ChatToolAnswer(ChatToolOutcome.Refused, answer.Body.Length > 0 ? answer.Body : $"status {answer.Status}");
    }

    public IReadOnlyList<ChatReadTool> ReadToolsFor(ClaimsPrincipal person) =>
        [.. Reads(person).Select(tool => schema.Describe(tool)).Select(t => new ChatReadTool(t.Name, t.Description ?? string.Empty, t.InputSchema))];

    public async Task<string> ReadAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, JsonElement> arguments, CancellationToken ct)
    {
        if (!Reads(person).Any(t => t.Name == tool)) return $"There is no read tool {tool} for you here.";
        var result = await caller.ReadAsAsync(person, catalog, new CallToolRequestParams
        {
            Name = tool, Arguments = arguments.ToDictionary(a => a.Key, a => a.Value),
        }, ct);
        return string.Join("\n", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
    }

    private IEnumerable<McpTool> Reads(ClaimsPrincipal person) => catalog.Tools.Where(tool =>
        tool.Effect == McpToolEffect.Read && tool.Bindings.All(b => HttpMethods.IsGet(b.Method)) && visibility.Shows(person, tool));
}
