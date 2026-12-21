using System.Text.Json;
using AgentSmith.Contracts.Data;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>2026-12-20-7534d: one Graph message as a row of the mail form, in the columns asked for — the sender's and the
/// recipients' addresses, the subject, when it was received, the preview, whether it has attachments and the text body.</summary>
public sealed class GraphMailRows
{
    /// <summary>The message properties a list selects.</summary>
    public const string Select = "id,from,toRecipients,subject,receivedDateTime,bodyPreview,hasAttachments";

    public IReadOnlyList<object?> Row(JsonElement message, IReadOnlyList<string> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        return [.. columns.Select(c => Value(message, c.ToLowerInvariant()))];
    }

    private static object? Value(JsonElement message, string column) => column switch
    {
        MailForm.Id => Text(message, "id"),
        MailForm.From => Address(Property(message, "from")),
        MailForm.To => Property(message, "toRecipients") is { ValueKind: JsonValueKind.Array } to
            ? string.Join(", ", to.EnumerateArray().Select(r => Address(r)).OfType<string>()) : null,
        MailForm.Subject => Text(message, "subject"),
        MailForm.Received => Text(message, "receivedDateTime"),
        MailForm.Preview => Text(message, "bodyPreview"),
        MailForm.HasAttachments => Property(message, "hasAttachments") is { ValueKind: JsonValueKind.True or JsonValueKind.False } b && b.GetBoolean(),
        MailForm.Body => Property(message, "body") is { } body ? Text(body, "content") : null,
        _ => null,
    };

    private static string? Address(JsonElement? recipient) =>
        recipient is { } r && Property(r, "emailAddress") is { } e ? Text(e, "address") : null;

    private static string? Text(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    private static JsonElement? Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v : null;
}
