namespace AgentSmith.Contracts.Models;

/// <summary>
/// A run and the chat thread it reports back to. 2026-12-06-d153e: written when the follower finds a run on a ticket a
/// chat-linked conversation follows, and closed when its outcome was posted, so a run that waits days for an answer or
/// outlives the replica that bound it still finds its way back to the thread.
/// <para>
/// <see cref="ReplyEndpoint"/> is the address a platform needs beyond channel and thread to
/// post into the conversation (the Teams service URL); null where the platform has one
/// address. <see cref="QuestionId"/> is the last question of the run that was
/// posted to the thread; <see cref="QuestionJson"/> is set once it was posted with its buttons (2026-12-06-d153e).
/// <see cref="RequestedBy"/> is the person the thread's conversation belongs to.
/// </para>
/// </summary>
public sealed record ChatRunBindingFact(
    string RunId,
    string Platform,
    string ChannelId,
    string? ThreadId,
    string RequestedBy,
    string? ReplyEndpoint,
    DateTimeOffset BoundAt,
    string? QuestionId = null,
    string? QuestionJson = null);
