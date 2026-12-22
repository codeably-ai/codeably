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
/// 2026-12-20-7534c: a database connection names its <see cref="Provider"/> (<c>sqlserver</c> | <c>postgres</c>), the
/// <see cref="Slice"/> the data layer serves of it and the <see cref="AgentRowLimit"/> one agent call may ask for (absent:
/// data_layer.agent_row_limit); its <see cref="AuthSecret"/> names the connection-string secret.
/// 2026-12-20-7534d: a mail connection (delegated only) names the <see cref="ClientId"/> the on-behalf-of exchange runs as
/// (its <see cref="AuthSecret"/> names that client's secret), the <see cref="Mailbox"/> it reads (empty: the person's own)
/// and the <see cref="Folders"/> that are its slice (default Inbox); its <see cref="Slice"/> is derived from them.
/// 2026-12-20-7534g: an MCP connection names the <see cref="Tools"/> a run may call (empty: none) and a
/// <see cref="Transport"/> of <see cref="ConnectionTransports"/>.
/// 2026-12-21-428a: an MCP connection may name the <see cref="AuthHeader"/> its secret is sent in, raw (absent: Authorization:
/// Bearer); <see cref="ConnectionAuthHeader"/> holds the rule.
/// 2026-12-21-09b1a: a mail connection may be technical — app-only, its <see cref="Mailbox"/> required and the
/// <see cref="ProbeMailbox"/> its scope Test expects to be refused.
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
    string? Environment = null,
    string? Provider = null,
    IReadOnlyList<ConnectionSliceTable>? Slice = null,
    int? AgentRowLimit = null,
    string? ClientId = null,
    string? Mailbox = null,
    IReadOnlyList<string>? Folders = null,
    IReadOnlyList<string>? Tools = null,
    string? AuthHeader = null,
    string? ProbeMailbox = null)
{
    public McpServerEntity() : this(string.Empty, string.Empty, null, null) { }
}
