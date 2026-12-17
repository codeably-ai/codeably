using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// p0391a: the in-memory findings list, keyed by <see cref="StartupFinding.Identity"/>.
/// Startup reloads its configuration many times (every leader loop re-reads it), so the
/// same fault is recorded over and over — the key collapses those into one entry and the
/// newest wording wins. Insertion order is preserved so the operator reads the findings
/// in the order the server discovered them.
/// <para>
/// 2026-12-02-b4ac: <see cref="Changed"/> is raised outside the lock, and only when the list an
/// operator reads is different afterwards.
/// </para>
/// <para>
/// 2026-12-06-610a: a subsystem republishing its picture (<see cref="Republish"/>) clears and records again on
/// every configuration load. Measured op by op, each load was a change and FindingsChanged never stopped; a
/// republish is now measured whole, from the first scope's open to the last one's close.
/// </para>
/// </summary>
public sealed class StartupFindings : IStartupFindings
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, StartupFinding> _byIdentity = [];
    private readonly List<string> _order = [];
    private readonly Dictionary<string, OpenRepublish> _open = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Changed;

    public bool Record(StartupFinding finding)
    {
        bool changed, isNew;
        lock (_gate)
        {
            var isHeld = _byIdentity.TryGetValue(finding.Identity, out var held) && held == finding;
            _open.TryGetValue(finding.Subsystem, out var open);
            isNew = !isHeld && IsNewTo(open, finding);
            changed = !isHeld && open is null;
            if (held is null) _order.Add(finding.Identity);
            _byIdentity[finding.Identity] = finding;
        }
        if (changed) Changed?.Invoke();
        return isNew;
    }

    // Under _gate. 2026-12-17-3524c: in a republish, new only when absent before it opened and not recorded since (nested ones re-record).
    private static bool IsNewTo(OpenRepublish? open, StartupFinding finding) =>
        open is null || (!open.Before.Contains(finding) && open.Recorded.Add(finding));

    public void Clear(string subsystem)
    {
        bool changed;
        lock (_gate) changed = Remove(subsystem) && !_open.ContainsKey(subsystem);
        if (changed) Changed?.Invoke();
    }

    public IDisposable Republish(string subsystem)
    {
        lock (_gate)
        {
            if (_open.TryGetValue(subsystem, out var open)) open.Depth++;
            else _open[subsystem] = new OpenRepublish(Of(subsystem));
            Remove(subsystem);
        }
        return new Scope(this, subsystem);
    }

    private void Close(string subsystem)
    {
        bool changed;
        lock (_gate)
        {
            var open = _open[subsystem];
            if (--open.Depth > 0) return;
            _open.Remove(subsystem);
            changed = !open.Before.SetEquals(Of(subsystem));
        }
        if (changed) Changed?.Invoke();
    }

    // Under _gate.
    private bool Remove(string subsystem)
    {
        var stale = _byIdentity.Values.Where(f => Is(f, subsystem)).Select(f => f.Identity).ToList();
        foreach (var identity in stale)
        {
            _byIdentity.Remove(identity);
            _order.Remove(identity);
        }
        return stale.Count > 0;
    }

    // Under _gate.
    private HashSet<StartupFinding> Of(string subsystem) => [.. _byIdentity.Values.Where(f => Is(f, subsystem))];

    private static bool Is(StartupFinding finding, string subsystem) =>
        string.Equals(finding.Subsystem, subsystem, StringComparison.OrdinalIgnoreCase);

    private sealed class OpenRepublish(HashSet<StartupFinding> before)
    {
        public HashSet<StartupFinding> Before { get; } = before;

        /// <summary>2026-12-17-3524c: what was recorded since the first scope opened — nested republishes share it.</summary>
        public HashSet<StartupFinding> Recorded { get; } = [];
        public int Depth { get; set; } = 1;
    }

    private sealed class Scope(StartupFindings owner, string subsystem) : IDisposable
    {
        private int _closed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _closed, 1) == 0) owner.Close(subsystem);
        }
    }

    public IReadOnlyList<StartupFinding> All { get { lock (_gate) return _order.Select(id => _byIdentity[id]).ToList(); } }
}
