using System.Security.Claims;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153b: chat's way into codeably — an operator MCP tool called as a linked person, through the tool's own
/// route, so admission and permissions are the dashboard's. Without the dashboard API there is no MCP host to call.
/// </summary>
public interface IChatToolCalls
{
    /// <summary>Whether this installation serves the MCP tools and the spec-dialog routes at all.</summary>
    bool IsAvailable { get; }

    /// <summary>Calls the tool with these arguments (a null value is left out) as <paramref name="person"/>.</summary>
    Task<ChatToolAnswer> CallAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, string?> arguments, CancellationToken ct);
}
