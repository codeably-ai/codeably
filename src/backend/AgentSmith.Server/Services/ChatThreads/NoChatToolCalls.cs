using System.Security.Claims;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-06-d153b: the tool calls of an installation without the dashboard API — there is nothing to call.</summary>
internal sealed class NoChatToolCalls : IChatToolCalls
{
    public bool IsAvailable => false;

    public Task<ChatToolAnswer> CallAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, string?> arguments, CancellationToken ct) =>
        Task.FromResult(ChatToolAnswer.Unavailable);
}
