namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// A Slack ts as a reply addresses it. 2026-12-06-d153c: its reading as a time went with the typed-word binding.
/// </summary>
internal static class SlackTimestamp
{
    /// <summary>2026-12-06-d153b: the thread_ts a reply carries — none for a direct message, whose thread key is its
    /// channel and which is answered at the top level.</summary>
    internal static string? ThreadOf(string channelId, string? threadId) =>
        string.Equals(threadId, channelId, StringComparison.Ordinal) ? null : threadId;
}
