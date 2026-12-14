using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Server.Models;

/// <summary>
/// p0391a: the answer to "what is wrong with my installation". Degraded is the one flag
/// a banner needs; the counts let a caller decide how loudly to say it. 2026-12-14-666cj: <see cref="PassFinished"/> is
/// false while the first startup probe pass is still running — what is listed is what was recorded so far, so a
/// document that says not degraded is not a clean bill until it is true.
/// </summary>
public sealed record StartupFindingsResponse(
    bool Degraded,
    int Blocking,
    int Advisory,
    IReadOnlyList<StartupFindingView> Findings,
    bool PassFinished)
{
    public static StartupFindingsResponse From(IReadOnlyList<StartupFinding> findings, bool passFinished)
    {
        var blocking = findings.Count(f => f.IsBlocking);
        return new StartupFindingsResponse(
            blocking > 0, blocking, findings.Count - blocking,
            findings.Select(StartupFindingView.From).ToList(), passFinished);
    }
}
