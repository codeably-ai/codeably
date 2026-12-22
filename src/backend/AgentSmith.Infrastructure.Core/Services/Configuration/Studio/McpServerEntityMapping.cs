using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-12-20-7534b: both directions between a raw <c>mcp_servers:</c> entry and its studio entity, in a file of their
/// own — <see cref="ConfigCatalogMapper"/> and <see cref="RawConfigPatch"/> sit on the file-length baseline. No type
/// reads as mcp, no mode as technical; a word naming neither is refused rather than defaulted. Owner, frame and
/// approved agents are written only when the entity carries them; a sent frame with neither field clears it.
/// </summary>
internal static class McpServerEntityMapping
{
    public static McpServerEntity ToEntity(string id, RawMcpServerEntry raw) =>
        new(id, ConnectionTransports.Read(raw.Transport), raw.Url, raw.Auth, // 2026-12-20-7534g: 'http' reads as auto
            string.IsNullOrWhiteSpace(raw.Type) ? ConnectionTypes.Mcp : raw.Type,
            string.IsNullOrWhiteSpace(raw.Mode) ? ConnectionModes.Technical : raw.Mode,
            raw.Owner is { } owner ? new ConnectionOwner(owner.Principal, owner.Name) : null,
            raw.Frame is { } frame ? new ConnectionFrame(frame.MaxPeople, frame.Note) : null,
            [.. raw.ApprovedAgents], raw.Description, raw.Environment,
            raw.Provider, raw.Type == ConnectionTypes.Mail ? MailConnectionFields.Slice(raw) : DatabaseConnectionFields.Slice(raw), raw.AgentRowLimit, // 2026-12-20-7534c
            raw.ClientId, raw.Mailbox, raw.Type == ConnectionTypes.Mail ? MailConnectionFields.Folders(raw) : null, // 2026-12-20-7534d
            [.. raw.Tools], raw.AuthHeader, raw.ProbeMailbox); // 2026-12-20-7534g, 2026-12-21-428a, 2026-12-21-09b1a

    /// <summary>The studio's write: the auth must name a catalog secret (<see cref="ConfigReferentialValidator"/>).</summary>
    public static RawMcpServerEntry Apply(McpServerEntity entity, RawMcpServerEntry? existing, ConfigCatalog catalog)
    {
        ConfigReferentialValidator.ValidateMcpServer(entity, catalog);
        var mcp = existing ?? new RawMcpServerEntry();
        mcp.Transport = Word(ConnectionTransports.Read(entity.Transport), ConnectionTransports.Auto, ConnectionTransports.All, "transport"); // 7534g
        mcp.Url = entity.Url;
        mcp.Auth = string.IsNullOrWhiteSpace(entity.AuthSecret) ? null : entity.AuthSecret;
        mcp.Type = Word(entity.Type, ConnectionTypes.Mcp, ConnectionTypes.All, "type");
        mcp.Mode = Word(entity.Mode, ConnectionModes.Technical, ConnectionModes.All, "mode");
        if (entity.Owner is { } owner) mcp.Owner = new RawConnectionOwner { Principal = owner.Principal, Name = owner.Name };
        if (entity.Frame is { } frame) mcp.Frame = Frame(frame);
        if (entity.ApprovedAgents is { } agents) mcp.ApprovedAgents = [.. agents.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim())];
        mcp.Description = Blank(entity.Description);
        mcp.Environment = Blank(entity.Environment);
        DatabaseConnectionFields.Apply(entity, mcp); // 2026-12-20-7534c
        MailConnectionFields.Apply(entity, mcp); // 2026-12-20-7534d
        if (entity.Tools is { } tools) mcp.Tools = mcp.Type == ConnectionTypes.Mcp ? [.. tools.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.Ordinal)] : []; // 7534g
        mcp.AuthHeader = AuthHeader(entity, mcp.Type); // 2026-12-21-428a
        return mcp;
    }

    private static string? AuthHeader(McpServerEntity entity, string type)
    {
        if (type != ConnectionTypes.Mcp) return null;
        return ConnectionAuthHeader.Refusal(entity.Id, entity.AuthHeader) is { } refusal
            ? throw new ConfigurationException(refusal) : ConnectionAuthHeader.Read(entity.AuthHeader);
    }

    private static RawConnectionFrame? Frame(ConnectionFrame frame)
    {
        if (frame.MaxPeople is < 1)
            throw new ConfigurationException($"A connection's frame names at least one person; max_people {frame.MaxPeople} names none.");
        return frame.MaxPeople is null && Blank(frame.Note) is null
            ? null : new RawConnectionFrame { MaxPeople = frame.MaxPeople, Note = Blank(frame.Note) };
    }

    private static string Word(string? given, string fallback, IReadOnlyList<string> known, string field)
    {
        var word = string.IsNullOrWhiteSpace(given) ? fallback : given.Trim().ToLowerInvariant();
        return known.Contains(word, StringComparer.Ordinal) ? word
            : throw new ConfigurationException($"Unknown connection {field} '{given}'. Known: {string.Join(", ", known)}.");
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
