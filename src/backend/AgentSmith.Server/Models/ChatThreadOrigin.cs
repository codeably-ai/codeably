using AgentSmith.Server.Services;

namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153b: a chat thread as the origin a message names — <c>{platform}:{thread}</c> — so the thread's own
/// messages are not mirrored back into it, and another window's are shown with where they came from.
/// </summary>
public sealed record ChatThreadOrigin(string Platform, string ThreadId)
{
    public string Value => $"{Platform.ToLowerInvariant()}:{ThreadId}";

    /// <summary>The platform an origin names when it is a chat thread's, or the origin as written otherwise.</summary>
    public static string PlatformOf(string origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        var colon = origin.IndexOf(':', StringComparison.Ordinal);
        var head = colon > 0 ? origin[..colon] : origin;
        return head is DispatcherDefaults.PlatformSlack or DispatcherDefaults.PlatformTeams ? head : origin;
    }
}
