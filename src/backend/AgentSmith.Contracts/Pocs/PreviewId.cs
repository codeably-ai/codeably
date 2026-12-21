namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-20-7534j: a Previews row's id — a type of its own, so a store member keyed by it is never handed a PoC's
/// id. A PoC's preview is still addressed by its PoC; a branch preview only by this.</summary>
public readonly record struct PreviewId(long Value)
{
    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
