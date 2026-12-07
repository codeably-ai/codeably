using System.Security.Claims;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>2026-12-06-d153b: the operator tools as chat calls them — every call recorded with who made it, answered with
/// what the test set.</summary>
internal sealed class RecordingChatToolCalls : IChatToolCalls
{
    public bool IsAvailable { get; set; } = true;

    public ChatToolAnswer Answer { get; set; } = ChatToolAnswer.Done;

    public List<(ClaimsPrincipal Person, string Tool, IReadOnlyDictionary<string, string?> Arguments)> Calls { get; } = [];

    public Task<ChatToolAnswer> CallAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, string?> arguments, CancellationToken ct)
    {
        Calls.Add((person, tool, arguments));
        return Task.FromResult(Answer);
    }
}
