namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// p0327: hybrid-wait tuning for human dialogue, loaded from codeably.yml's
/// top-level <c>dialogue:</c> block. Below <see cref="HotWaitSeconds"/> a
/// DialogQuestion is awaited hot in-memory (cheap and latency-free for an
/// operator at the dashboard); past it an eligible ticket run checkpoints,
/// releases its compute, and resumes when the answer arrives.
/// </summary>
public sealed class DialogueGlobalConfig
{
    /// <summary>Hot in-memory wait window in seconds before an eligible run
    /// checkpoints and parks. Default 600 (10 minutes).</summary>
    public int HotWaitSeconds { get; set; } = 600;

    /// <summary>Timeout for the dialogue-routed approval question in seconds.
    /// When it elapses on a checkpointed run, the persisted DefaultAnswer
    /// ("reject") applies headless. Default 259200 (3 days).</summary>
    public int ApprovalTimeoutSeconds { get; set; } = 259_200;

    /// <summary>
    /// p0461: where this deployment's dashboard answers a parked run, e.g.
    /// <c>https://agentsmith.example.com</c>. A ticket comment that asks a question links
    /// to the run's page here so the reader is not left with the tracker as their only
    /// guess. Deliberately without a default: only the deployment knows its own address,
    /// and a guessed localhost printed into someone's work item is a broken link, so unset
    /// means the comment carries no link at all.
    /// </summary>
    public string? DashboardUrl { get; set; }

    /// <summary>
    /// 2026-11-17-f3a8a: the agent the admin assistant runs on — the installation's own conversation has no project to
    /// take one from. Unset means an admin's "codeably" conversation answers that it names none. 2026-12-06-d153d: the
    /// chat front desk runs on it too, and a chat message answers the same way when it names none.
    /// </summary>
    public string? AdminAgent { get; set; }

    /// <summary>2026-11-17-f3a8b: the most rows one admin assistant read returns — runs, events or calls. Default 50.</summary>
    public int AdminReadLimit { get; set; } = 50;

    /// <summary>2026-11-17-f3a8b: the most characters one admin assistant tool result carries; a longer one is cut and
    /// says so, and a prompt is read page by page in this size. Default 40000.</summary>
    public int AdminResultMaxChars { get; set; } = 40_000;

    /// <summary>2026-11-17-f9b0c: the longest HTML mock a design conversation keeps, below the tool-result bound
    /// so it reads back whole.</summary>
    public int MockMaxChars { get; set; } = 90_000;

    /// <summary>2026-11-17-f9b0c: the most mock versions one spec keeps in a conversation.</summary>
    public int MockVersionsPerSpec { get; set; } = 20;

    /// <summary>2026-11-17-f9b0c: the most mock versions a conversation keeps over all its specs.</summary>
    public int MockVersionsPerConversation { get; set; } = 100;

    /// <summary>2026-11-17-0207a: what a series master's own loops may spend over one series, in USD. The tickets' runs
    /// have their own caps; this bounds the judging, which runs on events, never on a timer.</summary>
    public decimal SeriesMasterBudgetUsd { get; set; } = 20m;

    /// <summary>2026-11-25-9992g: once no more than this is left of the series master's budget, in USD, the series asks the
    /// conversation once whether to raise the budget by <see cref="SeriesMasterBudgetUsd"/> or stop — before the master
    /// falls silent, not after. 0 asks only once it is spent.</summary>
    public decimal SeriesMasterBudgetAskUsd { get; set; } = 2m;

    /// <summary>2026-11-25-433fb: the most characters the series master's stored thread carries from earlier beats. Past it, the
    /// master writes notes (decisions and why, open questions, acts, plan) in place of its older beats, so a series that runs for
    /// days stays inside the master's context and its cost per beat. Default 60000, about 15k tokens.</summary>
    public int SeriesMasterThreadMaxChars { get; set; } = 60_000;

    /// <summary>2026-11-25-433fb: the latest beats a compaction of the series master's thread keeps verbatim. Default 4.</summary>
    public int SeriesMasterThreadKeepTurns { get; set; } = 4;

    /// <summary>2026-11-17-0207b: the series beat's cadence in minutes. 2026-11-25-96aec: no beat runs on a cadence any more;
    /// it is how long a series master's events wait after its loop failed before the next try.</summary>
    public int SeriesStatusMinutes { get; set; } = 15;

    /// <summary>2026-11-25-96aec: how long, in seconds, the oldest waiting event on a series' tickets may wait so the events
    /// arriving together reach its master as one turn; 0 wakes it at once. A cap on the delay, not a quiet period. Default 60.</summary>
    public int SeriesWakeSettleSeconds { get; set; } = 60;

    /// <summary>2026-11-17-0207c: how long a series waits on a question that names a recommendation before it takes the
    /// recommendation, in minutes — the operator's policy; a question without one waits for the operator.</summary>
    public int QuestionDefaultMinutes { get; set; } = 120;

    /// <summary>2026-11-28-d1ffb: whether a series question that names a recommendation is taken by default at all, after
    /// <see cref="QuestionDefaultMinutes"/> — the operator's policy. Off, every series question waits for the operator.
    /// Default on, as before the setting existed.</summary>
    public bool QuestionDefaultEnabled { get; set; } = true;

    /// <summary>2026-12-06-d153a: how long a chat link code works, in minutes — and, 2026-12-07-8c7f, how long the
    /// six-digit code its confirmation shows waits for the chat account to type it. Default 30.</summary>
    public int ChatLinkMinutes { get; set; } = 30;

    /// <summary>2026-12-06-d153d: the most characters of a chat thread's exchange with the front desk that the next turn is
    /// seeded with, newest kept. Each turn carries the whole exchange in its prompt, so this bounds what a long thread costs
    /// per message. Default 8000.</summary>
    public int FrontDeskHistoryChars { get; set; } = 8_000;

    /// <summary>2026-12-07-dce3d: how many days a chat thread's exchange with the front desk is kept after its last message.
    /// An exchange holds a person's own words and is only useful while a conversation at the desk might go on; the daily
    /// retention pass deletes it afterwards. 0 keeps it until the thread links to a conversation. Default 30.</summary>
    public int FrontDeskRetentionDays { get; set; } = 30;

    /// <summary>2026-12-07-8c7f: how many codes a chat account may type against a link's confirmation before it stops
    /// working. Six digits are a million candidates; a few tries keep a guess out of reach. Default 3.</summary>
    public int ChatLinkAttempts { get; set; } = 3;

    /// <summary>2026-12-06-9801c: how long the MCP talk tool waits for a design turn before it answers that the turn still
    /// runs, in seconds — below a common MCP client's 60-second tool-call timeout, so the caller gets an answer rather than
    /// a cut call. A turn takes minutes; the caller calls talk again for its reply. Default 40.</summary>
    public int McpTalkWaitSeconds { get; set; } = 40;

    /// <summary>2026-12-15-4d80a: whether codeably speaks A2A (the anonymous Agent Card and /api/a2a); off, both answer 404, so an operator can withdraw the card that announces the installation. Default on.</summary>
    public bool A2aEnabled { get; set; } = true;
    /// <summary>2026-12-15-4d80a: how long a blocking A2A SendMessage waits for its turn, in seconds, before it answers the task as still working — below the 300 s after which the ingress and the dashboard's proxy cut a silent request. 2026-12-15-4d80b: and how long an A2A stream may see no change before it closes. Default 240.</summary>
    public int A2aWaitSeconds { get; set; } = 240;

    /// <summary>2026-12-07-77d3d: the most questions one ask_human call asks together — what one card on Work it out
    /// keeps readable. Default 4.</summary>
    public int QuestionBatchMax { get; set; } = 4;
}
