namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// A spec-dialog design session (p0315a). Lives in the relational
/// system-of-record — NOT in Redis — because this deployment's Redis is
/// volatile and a design transcript must survive a flush/restart. Keyed by
/// chat thread (Platform + ThreadId) so parallel threads stay isolated;
/// SessionId is the short handle used by "/spec resume &lt;id&gt;".
/// </summary>
public sealed class SpecDialogSession : EntityBase
{
    public long Id { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ChannelId { get; set; } = string.Empty;
    public string ThreadId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;

    /// <summary>Active scope: the project the session is grounded on.</summary>
    public string Project { get; set; } = string.Empty;

    /// <summary>JSON array of repo names within the active scope.</summary>
    public string ReposJson { get; set; } = "[]";

    /// <summary>JSON array of ordered user/assistant transcript turns.</summary>
    public string TranscriptJson { get; set; } = "[]";

    // 2026-11-17-a0b6d: the proposals themselves — awaiting, reviewing, filing — are rows of SpecDialogProposal.

    /// <summary>
    /// 2026-11-10-d854c: the run id of the turn running now, written as its pipeline grounds the turn. Never cleared —
    /// after a crash it still names the turn that died, whose steps and last draft are kept on that run.
    /// </summary>
    public string? RunningRunId { get; set; }

    /// <summary>JSON of what the latest filing attempt created, and its error if it stopped.</summary>
    public string? LatestFilingJson { get; set; }

    /// <summary>
    /// 2026-09-20-4b0af: what this conversation is ABOUT, in the conversation's own language —
    /// minted once from its opening exchange and never revised, so a heading cannot rename
    /// itself under a reader. Null on every conversation that existed before the mint did, and
    /// on every one whose mint was refused or failed; the heading then falls back to the first
    /// line the person wrote, which is what it always showed.
    /// </summary>
    public string? Subject { get; set; }

    /// <summary>
    /// 2026-11-05-862ea: the work picture the design partner stated, as JSON (kind, truth, size); replaced when it
    /// records a correction. Null until one is stated, and on every conversation older than the column.
    /// </summary>
    public string? WorkPictureJson { get; set; }

    /// <summary>
    /// 2026-09-25-8e51b: the tracker CONNECTION this conversation's ticket lives on, and the
    /// ticket in the spelling the approval record uses — the spec key, which lowercases the id and
    /// collapses every non-alphanumeric character. Both null for a conversation that belongs to no
    /// ticket, which is every conversation that existed before this.
    /// <para>
    /// The spelling matters: a raw id would make DPG-1239 and dpg-1239 two conversations on a
    /// case-sensitive database and ONE approval record — two drafts of the artifact this pair
    /// exists to keep single — and one conversation on a case-insensitive one.
    /// </para>
    /// </summary>
    public string? Tracker { get; set; }

    /// <inheritdoc cref="Tracker"/>
    public string? TicketKey { get; set; }

    /// <summary>
    /// 2026-12-07-0861: who opened the conversation — <see cref="SpecDialogOrigin.Person"/> or
    /// <see cref="SpecDialogOrigin.Series"/> — set once at open and never changed, so a series conversation the
    /// person later answers in stays where it was listed. Every conversation older than the column is a person's.
    /// </summary>
    public string Origin { get; set; } = SpecDialogOrigin.Person;

    /// <summary>2026-12-07-77d3f: the PoC this conversation builds — set when shape_poc creates it, or when a maker opens a
    /// PoC's conversation; null for every other conversation and for a PoC chat not shaped yet.</summary>
    public long? PocId { get; set; }

    /// <summary>2026-12-07-77d3f: who may write in a PoC conversation now (a principal), and since when (UTC ticks) — claimed
    /// by each message, lapsing pocs.chat.claim_idle_seconds after it unless the turn still runs.</summary>
    public string? HolderId { get; set; }

    /// <inheritdoc cref="HolderId"/>
    public long? HeldAtTicks { get; set; }

    /// <summary>2026-12-20-7534h: the investigate run this conversation has not had back yet (one at a time, set from null,
    /// cleared by the replica that returns it) and who asked, as JSON (InvestigationPoster), to return it as them.</summary>
    public string? InvestigationRunId { get; set; }

    /// <inheritdoc cref="InvestigationRunId"/>
    public string? InvestigationPosterJson { get; set; }

    /// <summary>2026-12-20-7534h: a finding came back here; the proposal filed next waits for a person. Cleared when filed.</summary>
    public bool HumanReview { get; set; }

    /// <summary>False once the session is closed or forked away from.</summary>
    public bool IsOpen { get; set; } = true;

    public DateTimeOffset LastActivityAt { get; set; }
}

/// <summary>2026-12-07-0861: the values of <see cref="SpecDialogSession.Origin"/>.</summary>
public static class SpecDialogOrigin
{
    /// <summary>A person opened it: the dashboard, a chat thread, an agent acting for them over MCP.</summary>
    public const string Person = "person";

    /// <summary>A series opened it in the person's name, writing to a member ticket that had no conversation.</summary>
    public const string Series = "series";

    /// <summary>2026-12-07-77d3f: a PoC conversation (Chat a PoC) — its turns build an app; it has a workspace of its own and
    /// is not one of the bar's tabs.</summary>
    public const string Poc = "poc";

    /// <summary>Both, in the order the list shows them.</summary>
    public static IReadOnlyList<string> All => [Person, Series];
}
