using System.Security.Claims;
using System.Text.Json;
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

    /// <summary>2026-12-06-d153d: the tools labelled Read whose every route is a GET and that <paramref name="person"/> may
    /// use, each with its input schema — what the chat front desk reads with.</summary>
    IReadOnlyList<ChatReadTool> ReadToolsFor(ClaimsPrincipal person);

    /// <summary>2026-12-06-d153d: a read tool's answer as text, called as <paramref name="person"/>; a tool
    /// <see cref="ReadToolsFor"/> does not offer that person is refused without a call.</summary>
    Task<string> ReadAsync(
        ClaimsPrincipal person, string tool, IReadOnlyDictionary<string, JsonElement> arguments, CancellationToken ct);
}
