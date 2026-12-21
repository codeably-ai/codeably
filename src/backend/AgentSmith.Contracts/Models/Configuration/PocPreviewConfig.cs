using System.Text.RegularExpressions;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-07-77d3e: a chat-built PoC's preview app, from <c>pocs.preview</c> — how long it stays awake without activity,
/// how long a wake may take, how many previews may be awake at once across the installation (null: no bound), the
/// largest sync the dev server takes, and the dev container's memory and storage limits. Absent values read their
/// defaults; the load and the settings store refuse what <see cref="Problems"/> names, never clamping it.
/// </summary>
public sealed partial class PocPreviewConfig
{
    public const string Key = "pocs.preview";
    public const string IdleSecondsKey = Key + ".idle_seconds";
    public const string WakeDeadlineSecondsKey = Key + ".wake_deadline_seconds";
    public const string MaxAwakeKey = Key + ".max_awake";
    public const string MaxAwakePerProjectKey = Key + ".max_awake_per_project";
    public const string SyncMaxBytesKey = Key + ".sync_max_bytes";
    public const string MemoryLimitKey = Key + ".memory_limit";
    public const string StorageLimitKey = Key + ".storage_limit";
    public const string CheckTimeoutSecondsKey = Key + ".check_timeout_seconds";

    /// <summary>Seconds without a message, a sync or a visible workspace after which a preview is put to sleep.</summary>
    public int IdleSeconds { get; set; } = 300;

    /// <summary>Seconds a wake may take until the preview answers; after them the wake fails.</summary>
    public int WakeDeadlineSeconds { get; set; } = 120;

    /// <summary>The most previews awake or waking at once on this installation, all targets together; null bounds nothing.</summary>
    public int? MaxAwake { get; set; }

    /// <summary>2026-12-20-7534j: the most ticket branch previews awake or waking at once in one project; null bounds nothing.
    /// PoC previews do not count against it.</summary>
    public int? MaxAwakePerProject { get; set; } = 2;

    /// <summary>The largest sync body the preview's dev server takes (POC_SYNC_MAX_BYTES), 25 MB by default.</summary>
    public int SyncMaxBytes { get; set; } = 26_214_400;

    /// <summary>The dev container's memory limit, a Kubernetes quantity.</summary>
    public string MemoryLimit { get; set; } = "1Gi";

    /// <summary>The size of the dev container's /work volume and its ephemeral-storage limit, a Kubernetes quantity.</summary>
    public string StorageLimit { get; set; } = "2Gi";

    /// <summary>2026-12-10-0bceb: seconds the type check before a PoC change is pushed may take; a check that runs longer
    /// counts as failed and pushes nothing.</summary>
    public int CheckTimeoutSeconds { get; set; } = 120;

    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (IdleSeconds is < 60 or > 86_400)
            problems.Add($"{IdleSecondsKey} is {IdleSeconds}; it must be 60 to 86400, because a preview put to sleep within a minute "
                + "sleeps between two messages, and one awake longer than a day holds a dev pod nobody looks at");
        if (WakeDeadlineSeconds is < 30 or > 1800)
            problems.Add($"{WakeDeadlineSecondsKey} is {WakeDeadlineSeconds}; it must be 30 to 1800, because Argo CD, the image pull "
                + "and npm's first start take at least half a minute, and a longer wait keeps a person in front of an empty frame");
        if (MaxAwake is < 1)
            problems.Add($"{MaxAwakeKey} is {MaxAwake}; it must be 1 or more, or empty for no bound, because 0 would refuse every preview");
        if (MaxAwakePerProject is < 1)
            problems.Add($"{MaxAwakePerProjectKey} is {MaxAwakePerProject}; it must be 1 or more, or empty for no bound, because 0 would "
                + "refuse every ticket preview");
        if (SyncMaxBytes is < 1_048_576 or > 268_435_456)
            problems.Add($"{SyncMaxBytesKey} is {SyncMaxBytes}; it must be 1048576 to 268435456 (1 to 256 MB), because a sync carries "
                + "the whole app folder after a wake and the dev server holds it in memory");
        if (CheckTimeoutSeconds is < 15 or > 900)
            problems.Add($"{CheckTimeoutSecondsKey} is {CheckTimeoutSeconds}; it must be 15 to 900, because the type check of web and "
                + "api takes seconds on a warm sandbox, and a longer wait holds the person's turn before anything reaches the preview");
        problems.AddRange(QuantityProblems(MemoryLimitKey, MemoryLimit, "the dev container's memory limit"));
        problems.AddRange(QuantityProblems(StorageLimitKey, StorageLimit, "the size of the dev container's /work volume"));
        return problems;
    }

    private static IEnumerable<string> QuantityProblems(string key, string value, string what)
    {
        if (!Quantity().IsMatch(value ?? string.Empty))
            yield return $"{key} is '{value}'; it must be a Kubernetes quantity such as 512Mi or 2Gi, because it becomes {what}";
    }

    [GeneratedRegex("^[1-9][0-9]{0,5}(Ki|Mi|Gi|K|M|G)$")]
    private static partial Regex Quantity();
}
