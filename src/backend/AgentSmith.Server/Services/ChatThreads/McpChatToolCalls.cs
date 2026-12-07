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
/// route's own words.
/// </summary>
internal sealed class McpChatToolCalls(
    McpToolCaller caller, [FromKeyedServices(McpCatalogKey.Operator)] McpToolCatalog catalog) : IChatToolCalls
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
}
