namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3f: the server's half of shape_poc, acting as the person whose message runs the turn: a new PoC passes the
/// import's checks (title, address free on the target, per-person limit, the caller's poc- project provisioned) and is
/// written in state drafting, bound to the conversation; a PoC the conversation already shaped changes its data and
/// sign-in only.
/// </summary>
public interface IPocShaper
{
    Task<PocShapeAnswer> ShapeAsync(PocShapeOrder order, CancellationToken ct);
}
