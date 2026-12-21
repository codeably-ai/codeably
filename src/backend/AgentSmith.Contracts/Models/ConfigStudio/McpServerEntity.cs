namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// Editable studio view of one connection of the <c>mcp_servers:</c> catalog. <see cref="AuthSecret"/>
/// carries the NAME of a catalog secret — never a value; the store refuses a name the secrets catalog
/// does not hold. 2026-12-20-7534b: the entry grew into a typed, read-only connection — <see cref="Type"/>
/// (<see cref="ConnectionTypes"/>), <see cref="Mode"/> (<see cref="ConnectionModes"/>), the person who
/// <see cref="Owner"/>s it, the persons-only <see cref="Frame"/>, the agents approved to read it, a
/// description for agents and a free environment label. An entry stored without a type reads as an
/// MCP server used technically. <see cref="Owner"/>, <see cref="Frame"/> and <see cref="ApprovedAgents"/>
/// are nullable for the reason ProjectEntity.Templates is: absent leaves the stored value alone.
/// </summary>
public sealed record McpServerEntity(
    string Id,
    string Transport,
    string? Url,
    string? AuthSecret,
    string Type = ConnectionTypes.Mcp,
    string Mode = ConnectionModes.Technical,
    ConnectionOwner? Owner = null,
    ConnectionFrame? Frame = null,
    IReadOnlyList<string>? ApprovedAgents = null,
    string? Description = null,
    string? Environment = null)
{
    public McpServerEntity() : this(string.Empty, string.Empty, null, null) { }
}
