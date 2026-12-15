using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: ListTasks' opaque page token — the last activity and session id of the last task served. Tasks run
/// newest first, then by session id; the next page starts after the cursor in that order, so a conversation that moves
/// while a caller pages is not served twice.
/// </summary>
internal sealed record A2aListCursor(DateTimeOffset At, string SessionId)
{
    public string Encode() =>
        WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes($"{At.UtcTicks.ToString(CultureInfo.InvariantCulture)}|{SessionId}"));

    public static A2aListCursor Decode(string token)
    {
        try
        {
            var text = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            var bar = text.IndexOf('|', StringComparison.Ordinal);
            if (bar > 0 && long.TryParse(text[..bar], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks))
                return new A2aListCursor(new DateTimeOffset(ticks, TimeSpan.Zero), text[(bar + 1)..]);
        }
        catch (Exception unreadable) when (unreadable is FormatException or ArgumentOutOfRangeException)
        {
        }
        throw A2aErrors.Params("pageToken is not a token ListTasks gave; send the nextPageToken of the page before.");
    }

    /// <summary>Whether a task with this activity and session id comes after the cursor, newest first.</summary>
    public bool Precedes(DateTimeOffset at, string sessionId) =>
        at < At || (at == At && string.CompareOrdinal(sessionId, SessionId) < 0);
}
