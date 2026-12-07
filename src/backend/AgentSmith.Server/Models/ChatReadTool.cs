using System.Text.Json;

namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153d: an MCP read tool as the chat front desk offers it to its model — name, description and the
/// input schema tools/list publishes for it.</summary>
public sealed record ChatReadTool(string Name, string Description, JsonElement InputSchema);
