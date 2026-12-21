using System.Text.Json;

namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534g: one tool an MCP connection offers — its name, description, input schema and whether the server
/// hints it only reads (an untrusted hint: the studio pre-ticks it, the admin decides).</summary>
public sealed record ConnectionToolInfo(string Name, string? Description, JsonElement InputSchema, bool? ReadOnlyHint);
