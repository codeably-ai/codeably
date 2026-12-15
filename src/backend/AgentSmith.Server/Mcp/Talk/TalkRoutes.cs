using System.Text.Json;
using AgentSmith.Contracts.Dialogue;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: talk's calls to the spec-dialog routes, with the caller's credential and as the
/// <see cref="TurnSurface.Agent"/> surface, so the turns it starts know an agent speaks. A refusal throws
/// <see cref="TalkRouteRefusedException"/> carrying the route's answer.
/// </summary>
internal sealed class TalkRoutes(McpRouteInvoker invoker, TalkViewReader views)
{
    public async Task<TalkView> ReadAsync(string conversation, string? authorization, CancellationToken ct)
    {
        var answer = await SendAsync(TalkBindings.View, authorization, ct, (TalkBindings.Conversation, conversation));
        return views.Read(answer.Body);
    }

    public Task SayAsync(string conversation, string text, string? project, string? proposalId, string? authorization,
        CancellationToken ct) =>
        SendAsync(TalkBindings.Messages, authorization, ct, (TalkBindings.Conversation, conversation),
            (TalkBindings.Message, text), (TalkBindings.Project, project), (TalkBindings.ProposalId, proposalId));

    /// <summary>2026-12-15-4d80a: any bound route with the caller's credential as the agent surface; A2A's filed-work,
    /// delete and list reads go through here.</summary>
    public async Task<McpRouteAnswer> SendAsync(
        McpBinding binding, string? authorization, CancellationToken ct, params (string Name, string? Value)[] values)
    {
        var arguments = values.Where(v => v.Value is not null)
            .ToDictionary(v => v.Name, v => JsonSerializer.SerializeToElement(v.Value), StringComparer.Ordinal);
        var answer = await invoker.SendAsync(new McpCall(binding, arguments), authorization, TurnSurface.Agent, ct);
        return answer.IsSuccess ? answer : throw new TalkRouteRefusedException(answer);
    }
}
