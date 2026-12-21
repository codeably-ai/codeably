namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>2026-11-23-c81ed: GET /api/pocs/{pocId} — the PoC's detail page: its names, host and URL (only while ready),
/// state, desired state, whether a delete is pending (the delete commit landed, its follow has not settled), its owner and
/// last run, which acts the caller may start, the readiness bound, and the audit trail oldest first.</summary>
internal sealed record PocDetailAnswer(
    long Id, string Name, string Project, string Target, string? Host, string? Url, string State, string OwnerName, string? LastRunId,
    PocDesiredView Desired, bool DeletePending, bool MayAct, PocActsView Acts, int ReadinessPathMaxChars, IReadOnlyList<PocAuditView> Audit)
{
    /// <summary>2026-11-23-c81ee: its lifetime; null for a PoC that is not live or whose target is gone.</summary>
    public Models.PocLifetimeView? Lifetime { get; init; }

    /// <summary>2026-12-01-7cfbc: the PoC's run still under way (PocRunGate), or null — the page re-reads while it is set.</summary>
    public string? LiveRunId { get; init; }

    /// <summary>2026-12-01-b518b: its last run, when that failed — the page's failure alert.</summary>
    public Models.PocLastFailureView? LastFailure { get; init; }

    /// <summary>2026-12-01-b518c: see PocListItem.ImageVersion.</summary>
    public string? ImageVersion { get; init; }

    /// <summary>2026-12-01-b518d: see PocListItem.Title and Address.</summary>
    public string Title { get; init; } = string.Empty;

    public string Address { get; init; } = string.Empty;

    /// <summary>2026-12-01-7adeb: the revision Retry would start again (Revisions.PocRetryRule), or null when none is offered.</summary>
    public int? RetryRevision { get; init; }

    /// <summary>2026-12-01-bfd2a: whether the caller may hand the PoC over to a project (pocs.admin, PoC not deleted).</summary>
    public bool MayTransfer { get; init; }

    /// <summary>2026-12-01-bfd2a: its hand-overs, newest first (PocTransferView).</summary>
    public IReadOnlyList<PocTransferView> Transfers { get; init; } = [];

    /// <summary>2026-12-02-8d8d: its cluster-act runs, newest first (PocActHistory) — the live card and the story's act rows.</summary>
    public IReadOnlyList<PocActRunView> ActRuns { get; init; } = [];

    /// <summary>2026-12-01-9351b: who makes it — the People panel.</summary>
    public Makers.PocMakersView? Makers { get; init; }

    /// <summary>2026-12-07-77d3g: its preview app's state (PocPreviewStates), null when never woken — the workspace's header.</summary>
    public string? PreviewState { get; init; }

    /// <summary>2026-12-07-77d3g: its first revision was an uploaded ZIP — no live preview; changes show after Publish.</summary>
    public bool FromZip { get; init; }

    /// <summary>2026-12-07-77d3g: its newest revision's number, null before the first — Publish names the next one.</summary>
    public int? LatestRevision { get; init; }

    /// <summary>2026-12-20-7534a: who its guard lets in (PocSignInModes) — the Sign-in panel.</summary>
    public string SignInMode { get; init; } = AgentSmith.Contracts.Pocs.PocSignInModes.Default;

    /// <summary>2026-12-20-7534a: whether the caller may make it public or end that (pocs.admin).</summary>
    public bool MaySetPublic { get; init; }

    /// <summary>2026-12-21-0b32: whether its guard was rendered and seen (PocGuardStates) — the Sign-in panel.</summary>
    public string GuardState { get; init; } = AgentSmith.Contracts.Pocs.PocGuardStates.None;
}
