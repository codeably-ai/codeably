using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// Posts into one chat thread on one platform without waiting for anything: a line of text, or
/// a question whose answer comes back later through the platform's interaction endpoint.
/// Unlike <see cref="IPlatformAdapter"/>, every call names the thread, so a run's replies land
/// where it was started rather than at the top of the channel.
/// </summary>
public interface IChatThreadAdapter
{
    string Platform { get; }

    /// <summary>The address beyond channel and thread this platform replies through, as known
    /// now; null when the platform needs none.</summary>
    string? ReplyEndpointFor(string channelId);

    Task PostAsync(ChatThread thread, string text, CancellationToken cancellationToken);

    /// <summary>2026-11-11-205fh: what the platform says it posted — its id, and its own time when it returns one (Slack's
    /// ts); Teams returns no time, so a card there is decided by its buttons.</summary>
    Task<PostedMessage> PostQuestionAsync(ChatThread thread, DialogQuestion question, CancellationToken cancellationToken);

    /// <summary>2026-12-06-d153b: replaces a posted question's buttons with what became of it (Slack chat.update,
    /// Teams UpdateActivityAsync), so a card nobody can decide any more no longer offers to.</summary>
    Task ClearQuestionAsync(ChatThread thread, string messageId, string questionText, string outcome, CancellationToken cancellationToken);

    /// <summary>2026-12-07-dce3b: sends the text to the person's direct chat with the bot and, once it arrived, the
    /// pointer line to the thread. Whether the person got the text; a failure is logged and returns false.</summary>
    Task<bool> PostPrivatelyAsync(ChatThread thread, ChatPrivateAddress to, string text, string pointer, CancellationToken cancellationToken);

    /// <summary>2026-12-08-c513a: shows that a turn runs for <paramref name="messageId"/> (Slack: an hourglass reaction on
    /// it; Teams: a typing activity). A platform that shows nothing does nothing.</summary>
    Task ShowBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>2026-12-08-c513a: takes back what <see cref="ShowBusyAsync"/> showed on <paramref name="messageId"/>.</summary>
    Task ClearBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>2026-12-08-c513a: how often the busy sign must be shown again to stay visible (Teams' typing fades after a
    /// few seconds); null when it stays until cleared.</summary>
    TimeSpan? BusyRepeat => null;
}

/// <summary>2026-11-11-205fh: a posted message as the platform reported it. 2026-12-06-d153c: its time went with the
/// typed-word binding that read it.</summary>
public sealed record PostedMessage(string? Id);
