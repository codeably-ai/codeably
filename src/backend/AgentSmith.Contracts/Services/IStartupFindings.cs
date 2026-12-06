using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// p0391a: the live list of what is wrong with this installation. Startup dependencies
/// and configuration rules record into it instead of throwing; the findings endpoint and
/// the dashboard read it. <see cref="Clear"/> lets a subsystem re-probe and publish a
/// current picture, so a fault that heals stops being reported.
/// </summary>
public interface IStartupFindings
{
    void Record(StartupFinding finding);

    void Clear(string subsystem);

    /// <summary>
    /// 2026-12-06-610a: clears <paramref name="subsystem"/> to publish its current picture, recorded before the scope is
    /// disposed. While any scope of the subsystem is open, its records and clears raise no <see cref="Changed"/>; when the
    /// last one closes, Changed is raised once, and only if the subsystem's findings differ from those before the first
    /// opened. A clear followed by recording the same findings again is no change an operator could see.
    /// </summary>
    IDisposable Republish(string subsystem);

    IReadOnlyList<StartupFinding> All { get; }

    /// <summary>
    /// 2026-12-02-b4ac: raised after a record or a clear changed what <see cref="All"/> answers — a new or
    /// reworded finding, or a clear that removed one. A finding recorded again unchanged raises nothing.
    /// A handler can run under the recorder's own lock, so it returns at once and records nothing itself.
    /// </summary>
    event Action? Changed;
}
