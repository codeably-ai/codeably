using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-12-20-7534d: the mail half of a connection, both directions. A mail connection is delegated — it reads with the
/// person's own access, never a credential of its own — and names the client id its on-behalf-of exchange runs as. Its
/// folders are its slice (none: Inbox), read back as one slice table each; any other type holds none of these fields.
/// Whether the client fits the installation's authority is checked where that authority is known (the connection route).
/// </summary>
internal static class MailConnectionFields
{
    public static IReadOnlyList<string> Folders(RawMcpServerEntry raw) => MailForm.FoldersOf(raw.Folders);

    public static IReadOnlyList<ConnectionSliceTable> Slice(RawMcpServerEntry raw) => MailForm.SliceOf(raw.Folders);

    public static void Apply(McpServerEntity entity, RawMcpServerEntry raw)
    {
        if (raw.Type != ConnectionTypes.Mail)
        {
            (raw.ClientId, raw.Mailbox, raw.Folders) = (null, null, []);
            return;
        }
        if (raw.Mode != ConnectionModes.Delegated)
            throw new ConfigurationException($"Mail connection '{entity.Id}' is {raw.Mode} (mcp_servers.{entity.Id}.mode); a mailbox is read only with the person's own access, so its mode is delegated.");
        raw.ClientId = Blank(entity.ClientId);
        raw.Mailbox = Blank(entity.Mailbox);
        if (entity.Folders is { } folders) raw.Folders = [.. MailForm.FoldersOf(folders)];
        else if (raw.Folders.Count == 0) raw.Folders = [MailForm.DefaultFolder];
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
