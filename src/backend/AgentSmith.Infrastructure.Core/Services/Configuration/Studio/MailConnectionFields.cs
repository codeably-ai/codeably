using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Studio;

/// <summary>
/// 2026-12-20-7534d: the mail half of a connection, both directions. A delegated mail connection reads with the person's own
/// access and names the client id its on-behalf-of exchange runs as. Its folders are its slice (none: Inbox), read back as one
/// slice table each; any other type holds none of these fields. Whether the client fits the installation's authority is
/// checked where that authority is known (the connection route).
/// 2026-12-21-09b1a: a technical mail connection reads one mailbox app-only; it names its client id, its secret, the mailbox
/// and the probe mailbox its scope Test expects refused, each refused here when missing, naming the key.
/// </summary>
internal static class MailConnectionFields
{
    public static IReadOnlyList<string> Folders(RawMcpServerEntry raw) => MailForm.FoldersOf(raw.Folders);

    public static IReadOnlyList<ConnectionSliceTable> Slice(RawMcpServerEntry raw) => MailForm.SliceOf(raw.Folders);

    public static void Apply(McpServerEntity entity, RawMcpServerEntry raw)
    {
        if (raw.Type != ConnectionTypes.Mail)
        {
            (raw.ClientId, raw.Mailbox, raw.Folders, raw.ProbeMailbox) = (null, null, [], null);
            return;
        }
        raw.ClientId = Blank(entity.ClientId);
        raw.Mailbox = Blank(entity.Mailbox);
        raw.ProbeMailbox = raw.Mode == ConnectionModes.Technical ? Blank(entity.ProbeMailbox) : null;
        if (entity.Folders is { } folders) raw.Folders = [.. MailForm.FoldersOf(folders)];
        else if (raw.Folders.Count == 0) raw.Folders = [MailForm.DefaultFolder];
        if (raw.Mode == ConnectionModes.Technical) RequireTechnical(entity.Id, raw);
    }

    private static void RequireTechnical(string id, RawMcpServerEntry raw)
    {
        var missing = raw.ClientId is null ? "client_id" : raw.Auth is null ? "auth" : raw.Mailbox is null ? "mailbox"
            : raw.ProbeMailbox is null ? "probe_mailbox" : null;
        if (missing is not null)
            throw new ConfigurationException($"Technical mail connection '{id}' names no {missing} (mcp_servers.{id}.{missing}): it reads one mailbox app-only, as its own client, and its Test needs a mailbox outside its scope to probe.");
        if (string.Equals(raw.Mailbox, raw.ProbeMailbox, StringComparison.OrdinalIgnoreCase))
            throw new ConfigurationException($"Technical mail connection '{id}' probes the mailbox it reads (mcp_servers.{id}.probe_mailbox): the probe is a mailbox outside its scope.");
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
