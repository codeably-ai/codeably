namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-17-3524a: the sandbox PoC git work runs in, from <c>pocs.git_sandbox</c>. Each server keeps one for
/// <see cref="KeepSeconds"/> after its last operation, so the next one skips the pod start; 0 opens a fresh sandbox per
/// operation. <see cref="WarmOnStart"/> starts it once the server has started. The load and the settings store refuse what
/// <see cref="Problems"/> names, never clamping it.
/// </summary>
public sealed class PocGitSandboxConfig
{
    public const string Key = "pocs.git_sandbox";
    public const string KeepSecondsKey = Key + ".keep_seconds";
    public const string WarmOnStartKey = Key + ".warm_on_start";

    /// <summary>Seconds the kept sandbox stays after the last PoC git operation; 0 keeps none.</summary>
    public int KeepSeconds { get; set; } = 7200;

    /// <summary>Whether the server starts the kept sandbox once it has started, before the first PoC git operation.</summary>
    public bool WarmOnStart { get; set; }

    public IReadOnlyList<string> Problems() =>
        KeepSeconds is 0 or (>= 300 and <= 7_776_000)
            ? []
            : [$"{KeepSecondsKey} is {KeepSeconds}; it must be 0 or 300 to 7776000 (90 days), because 0 keeps no sandbox, a shorter "
                + "keep ends between two operations of one PoC change, and a longer one holds a pod nobody uses"];
}
