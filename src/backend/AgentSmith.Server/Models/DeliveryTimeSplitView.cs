namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-14-666cf: where a run's time went, in seconds. LLM and sandbox are the steps' recorded sums; waiting is the
/// gaps after a park on a person; CI &amp; deploy is the PoC build, GitOps commit and rollout follow steps less their LLM
/// and sandbox time; Other is the launches' time no measure covers, never below 0. A capacity wait counts nowhere; a
/// code run's pull-request CI has no recorded duration and is not in it.
/// </summary>
public sealed record DeliveryTimeSplitView(
    double LlmSeconds, double SandboxSeconds, double WaitingSeconds, double CiDeploySeconds, double OtherSeconds)
{
    public static DeliveryTimeSplitView Zero { get; } = new(0, 0, 0, 0, 0);

    public double TotalSeconds => LlmSeconds + SandboxSeconds + WaitingSeconds + CiDeploySeconds + OtherSeconds;

    /// <summary>The largest part's name (llm, sandbox, waiting, ciDeploy, other); null when nothing was counted.</summary>
    public string? Largest => TotalSeconds <= 0 ? null : new[]
    {
        ("llm", LlmSeconds), ("sandbox", SandboxSeconds), ("waiting", WaitingSeconds), ("ciDeploy", CiDeploySeconds),
        ("other", OtherSeconds),
    }.MaxBy(p => p.Item2).Item1;

    public DeliveryTimeSplitView Plus(DeliveryTimeSplitView other) => new(
        LlmSeconds + other.LlmSeconds, SandboxSeconds + other.SandboxSeconds, WaitingSeconds + other.WaitingSeconds,
        CiDeploySeconds + other.CiDeploySeconds, OtherSeconds + other.OtherSeconds);
}
