using System.Security.Claims;
using System.Text.Json;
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

    /// <summary>2026-12-06-d153d: the read tools the front desk is offered, and what each read answers.</summary>
    public List<ChatReadTool> ReadTools { get; } = [];

    public Dictionary<string, string> ReadAnswers { get; } = [];

    public List<(ClaimsPrincipal Person, string Tool)> Reads { get; } = [];

    public IReadOnlyList<ChatReadTool> ReadToolsFor(ClaimsPrincipal person) => ReadTools;

    public Task<string> ReadAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, JsonElement> arguments, CancellationToken ct)
    {
        Reads.Add((person, tool));
        return Task.FromResult(ReadAnswers.GetValueOrDefault(tool, "{}"));
    }
}
