using AgentSmith.Contracts.Runs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: where one run's time went, from its launches (RunSegment) rather than its agent seconds, which a
/// relaunch resets to the last launch while the step sums cover every one. Active is the launches' summed spans;
/// waiting the gaps after a launch that parked on a person, to the next launch (or, still parked, to now); LLM and
/// sandbox the steps' sums; CI &amp; deploy the CI &amp; deploy steps less their LLM and sandbox time; Other the active time
/// none of those cover, never below 0. A capacity wait counts nowhere. A run with no launch rows counts its agent
/// seconds as active.
/// </summary>
public sealed class DeliveryTimeSplitter
{
    public DeliveryTimeSplitView Of(
        DeliveryAttemptRow run, double agentSeconds, IReadOnlyList<DeliveryStepSum> steps,
        IReadOnlyList<DeliverySegmentRow> segments, DateTimeOffset now)
    {
        var ordered = segments.OrderBy(s => s.StartedAt).ToList();
        var end = run.FinishedAt ?? now;
        var active = ordered.Count == 0 ? agentSeconds : ordered.Sum(s => Seconds(s.StartedAt, s.EndedAt ?? end));
        var llm = steps.Sum(s => s.LlmMs) / 1000d;
        var sandbox = steps.Sum(s => s.SandboxMs) / 1000d;
        var ci = steps.Where(s => s.IsCiDeploy).Sum(s => Math.Max(0, s.Seconds - (s.LlmMs + s.SandboxMs) / 1000d));
        return new DeliveryTimeSplitView(
            llm, sandbox, Waiting(ordered, run, now), ci, Math.Max(0, active - llm - sandbox - ci));
    }

    private static double Waiting(List<DeliverySegmentRow> ordered, DeliveryAttemptRow run, DateTimeOffset now)
    {
        var waiting = 0d;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].EndStatus != RunStatuses.WaitingForInput || ordered[i].EndedAt is not { } parked) continue;
            var resumed = i + 1 < ordered.Count ? ordered[i + 1].StartedAt : StillParked(run) ? now : run.FinishedAt ?? now;
            waiting += Seconds(parked, resumed);
        }
        return waiting;
    }

    private static bool StillParked(DeliveryAttemptRow run) => run.Status == RunStatuses.WaitingForInput;

    private static double Seconds(DateTimeOffset from, DateTimeOffset to) => Math.Max(0, (to - from).TotalSeconds);
}
