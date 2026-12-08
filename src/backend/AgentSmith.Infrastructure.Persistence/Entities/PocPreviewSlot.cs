namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-07-77d3e: the installation's one counter of PoC previews awake or waking (table PocPreviewSlots, one row
/// <see cref="TheRow"/>). A wake takes a slot with UPDATE … SET Awake = Awake + 1 WHERE Awake &lt; max — one row changed is
/// a slot on every provider, two wakes at max − 1 let one through; a sleep, a failed wake and a removed preview give it
/// back; the sleeper recounts it from the Poc rows on every pass.
/// </summary>
public sealed class PocPreviewSlot
{
    public const int TheRow = 1; // not a limit: the key of the table's one row

    public int Id { get; set; }

    public int Awake { get; set; }
}
