namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: a run's steps summed, apart for the CI &amp; deploy steps (<see cref="IsCiDeploy"/>) and the rest —
/// their wall seconds, model milliseconds and sandbox milliseconds.
/// </summary>
public sealed record DeliveryStepSum(string RunId, bool IsCiDeploy, double Seconds, long LlmMs, long SandboxMs);
