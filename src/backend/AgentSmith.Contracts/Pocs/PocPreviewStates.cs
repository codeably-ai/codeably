namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3e: the states of a PoC's preview app (Pocs.PreviewState; null: never woken). A wake takes a slot of
/// pocs.preview.max_awake and writes <see cref="Waking"/>; its follow settles it <see cref="Awake"/>; a sync that failed
/// leaves <see cref="Unsynced"/>, so the next push sends the whole folder; a failed wake leaves <see cref="Failed"/>,
/// which the sleeper puts to sleep at its next pass (its pods may be starting); a sleep and a removed preview write
/// <see cref="Asleep"/> (or nothing) and give the slot back.
/// </summary>
public static class PocPreviewStates
{
    public const string Waking = "waking";
    public const string Awake = "awake";
    public const string Unsynced = "unsynced";
    public const string Asleep = "asleep";
    public const string Failed = "failed";

    /// <summary>Whether the preview holds a slot of pocs.preview.max_awake: everything but asleep and never woken.</summary>
    public static bool HoldsSlot(string? state) => state is Waking or Awake or Unsynced or Failed;

    /// <summary>Whether its dev server runs and takes syncs: awake or unsynced.</summary>
    public static bool IsUp(string? state) => state is Awake or Unsynced;
}
