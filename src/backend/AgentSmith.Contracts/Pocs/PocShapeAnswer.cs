namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3f: what shaping answered — the PoC (null when refused), whether this shape created it, and the
/// sentence the tool says.</summary>
public sealed record PocShapeAnswer(long? PocId, bool Created, string Said)
{
    public static PocShapeAnswer Refused(string why) => new(null, false, why);
}
