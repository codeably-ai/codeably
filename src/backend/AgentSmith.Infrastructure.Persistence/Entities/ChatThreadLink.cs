namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-06-d153b: a Slack or Teams thread as a second address of one Work it out conversation. One row per thread;
/// the dialog id is the one minted when the thread opened the conversation, and the session id is bound the first time
/// the conversation is found under it — after that the session's own dialog id is read each time, so a resume onto
/// another dialog keeps the thread. The card is the last proposal card posted to the thread, cleared when it ends.
/// </summary>
public sealed class ChatThreadLink : EntityBase
{
    public long Id { get; set; }

    /// <summary>The chat platform, lower-cased.</summary>
    public string Platform { get; set; } = string.Empty;

    public string ChannelId { get; set; } = string.Empty;

    /// <summary>The thread's key: Slack's thread ts, Slack's channel for a direct message, Teams' conversation id.</summary>
    public string ThreadId { get; set; } = string.Empty;

    /// <summary>The address a reply is posted through where the platform needs one (Teams' service url).</summary>
    public string? ReplyEndpoint { get; set; }

    public string DialogId { get; set; } = string.Empty;

    public string? SessionId { get; set; }

    public string Project { get; set; } = string.Empty;

    public string? TicketId { get; set; }

    /// <summary>The person who opened the conversation from the thread, as the session's owner subject.</summary>
    public string LinkedBy { get; set; } = string.Empty;

    public DateTimeOffset LinkedAt { get; set; }

    /// <summary>The platform's id of the proposal card last posted here, while its buttons are live.</summary>
    public string? CardMessageId { get; set; }

    /// <summary>The proposal that card shows.</summary>
    public string? CardProposalId { get; set; }
}
