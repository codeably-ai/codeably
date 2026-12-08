using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153b: a Slack or Teams thread as a window onto a Work it out conversation. <c>/spec</c> prepares one;
/// a message or a card click in a thread that shows one reaches it as the person who wrote it.
/// </summary>
public interface IChatThreadWindow
{
    /// <summary>Handles a /spec or a message in a linked thread; false leaves every other message to the caller.</summary>
    Task<bool> TryMessageAsync(ChatThreadMessage message, CancellationToken ct);

    /// <summary>Handles a click on the card a linked thread shows; false leaves any other click to the caller.</summary>
    Task<bool> TryClickAsync(ChatThreadClick click, CancellationToken ct);
}
