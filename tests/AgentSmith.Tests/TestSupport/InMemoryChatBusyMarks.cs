using AgentSmith.Server.Contracts;

namespace AgentSmith.Tests.TestSupport;

/// <summary>2026-12-08-c513a: the busy marks one Redis would hold for every replica, in memory.</summary>
internal sealed class InMemoryChatBusyMarks : IChatBusyMarks
{
    private readonly Dictionary<string, List<string>> _marks = [];

    /// <summary>A store that is down, as Redis can be.</summary>
    public bool Fails { get; set; }

    public IReadOnlyDictionary<string, List<string>> Marks => _marks;

    /// <summary>How long the last mark was to be kept.</summary>
    public TimeSpan? Lapse { get; private set; }

    public Task AddAsync(string key, string messageId, TimeSpan lapse, CancellationToken ct)
    {
        if (Fails) throw new TimeoutException("the store is down");
        lock (_marks)
        {
            Lapse = lapse;
            if (!_marks.TryGetValue(key, out var ids)) _marks[key] = ids = [];
            if (!ids.Contains(messageId)) ids.Add(messageId);
        }
        return Task.CompletedTask;
    }

    public Task<bool> StandsAsync(string key, CancellationToken ct)
    {
        lock (_marks) return Task.FromResult(_marks.ContainsKey(key));
    }

    public Task<IReadOnlyList<string>> TakeAsync(string key, CancellationToken ct)
    {
        lock (_marks)
        {
            IReadOnlyList<string> ids = _marks.Remove(key, out var taken) ? taken : [];
            return Task.FromResult(ids);
        }
    }
}
