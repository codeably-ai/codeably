using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: A2A's AgentCard, the fields this agent states (proto AgentCard, ProtoJSON).</summary>
internal sealed record A2aAgentCardDocument(
    string Name,
    string Description,
    IReadOnlyList<A2aAgentInterface> SupportedInterfaces,
    string Version,
    A2aAgentCapabilities Capabilities,
    JsonObject SecuritySchemes,
    JsonArray SecurityRequirements,
    IReadOnlyList<string> DefaultInputModes,
    IReadOnlyList<string> DefaultOutputModes,
    IReadOnlyList<A2aAgentSkill> Skills,
    string? DocumentationUrl = null);

/// <summary>2026-12-15-4d80a: where the agent answers, over which binding, in which protocol version.</summary>
internal sealed record A2aAgentInterface(string Url, string ProtocolBinding, string ProtocolVersion);

/// <summary>2026-12-15-4d80a: the optional capabilities; push is not offered. 2026-12-15-4d80b: streaming is.</summary>
internal sealed record A2aAgentCapabilities(bool Streaming, bool PushNotifications);

/// <summary>2026-12-15-4d80a: one skill the agent offers.</summary>
internal sealed record A2aAgentSkill(
    string Id, string Name, string Description, IReadOnlyList<string> Tags, IReadOnlyList<string> Examples);
