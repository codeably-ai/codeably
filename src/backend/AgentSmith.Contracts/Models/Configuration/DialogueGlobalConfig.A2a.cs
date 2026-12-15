namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-15-4d80c: the dialogue: block's A2A keys, apart from the rest, which is at its length ceiling.</summary>
public sealed partial class DialogueGlobalConfig
{
    /// <summary>2026-12-15-4d80a: whether codeably speaks A2A (the anonymous Agent Card and /api/a2a); off, both answer 404, so an operator can withdraw the card that announces the installation. Default on.</summary>
    public bool A2aEnabled { get; set; } = true;

    /// <summary>2026-12-15-4d80a: how long a blocking A2A SendMessage waits for its turn, in seconds, before it answers the task as still working — below the 300 s after which the ingress and the dashboard's proxy cut a silent request. 2026-12-15-4d80b: and how long an A2A stream may see no change before it closes. 2026-12-15-4d80c: and a push watch. Default 240.</summary>
    public int A2aWaitSeconds { get; set; } = 240;

    /// <summary>2026-12-15-4d80c: whether an A2A client may register a webhook the server POSTs a task's updates to. On, any
    /// holder of dialog.write may have the server send conversation content to a public https address of their choosing —
    /// new egress, so it is the operator's to turn on. It also needs a master key, which seals the webhook's credentials.
    /// Default off.</summary>
    public bool A2aPushEnabled { get; set; }

    /// <summary>2026-12-15-4d80c: the most push notification configs one caller holds on an A2A task — it bounds how many
    /// POSTs one update fans out to per caller; another caller's do not count. Default 5.</summary>
    public int A2aPushConfigsPerTask { get; set; } = 5;

    /// <summary>2026-12-15-4d80c: how long one webhook POST may take, in seconds, before it counts as failed; A2A recommends 10
    /// to 30. Default 15.</summary>
    public int A2aPushTimeoutSeconds { get; set; } = 15;
}
