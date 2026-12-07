using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using Microsoft.Extensions.AI;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: one MCP read tool as the front desk's model calls it — the name, description and input schema
/// tools/list publishes, and each call made as the linked person through <see cref="IChatToolCalls"/>.
/// </summary>
internal sealed class FrontDeskReadFunction(ChatReadTool tool, ClaimsPrincipal person, IChatToolCalls calls) : AIFunction
{
    public override string Name => tool.Name;

    public override string Description => tool.Description;

    public override JsonElement JsonSchema => tool.InputSchema;

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken) =>
        await calls.ReadAsync(person, tool.Name, Json(arguments), cancellationToken);

    private static Dictionary<string, JsonElement> Json(AIFunctionArguments arguments) =>
        arguments.Where(a => a.Value is not null).ToDictionary(
            a => a.Key, a => a.Value is JsonElement element ? element : JsonSerializer.SerializeToElement(a.Value));
}
