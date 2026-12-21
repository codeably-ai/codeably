using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534d: the form of a mail connection — every folder of its slice is a table of messages with these columns.
/// A list reads the form; a read of one message (a filter <c>id =</c>) answers its <see cref="Body"/> (the text body) too.
/// Filters: <c>from =</c> (an address), <c>received &gt;=</c> or <c>&gt;</c> (a date), and the query's search text.
/// </summary>
public static class MailForm
{
    public const string Id = "id";
    public const string From = "from";
    public const string To = "to";
    public const string Subject = "subject";
    public const string Received = "received";
    public const string Preview = "preview";
    public const string HasAttachments = "has_attachments";
    public const string Body = "body";

    /// <summary>The folder a mail connection reads when it names none.</summary>
    public const string DefaultFolder = "Inbox";

    /// <summary>The columns a list answers.</summary>
    public static IReadOnlyList<string> Listed { get; } = [Id, From, To, Subject, Received, Preview, HasAttachments];

    /// <summary>The slice a mail connection's folders make: one table per folder with the form's columns.</summary>
    public static IReadOnlyList<ConnectionSliceTable> SliceOf(IReadOnlyList<string>? folders) =>
        [.. FoldersOf(folders).Select(f => new ConnectionSliceTable(f, [.. Listed]))];

    /// <summary>The folders named, trimmed and once each; none names <see cref="DefaultFolder"/>.</summary>
    public static IReadOnlyList<string> FoldersOf(IReadOnlyList<string>? folders)
    {
        var named = (folders ?? []).Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return named.Count == 0 ? [DefaultFolder] : named;
    }
}
