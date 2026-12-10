namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-10-0e50c: what the anonymous-access probe found — for each read operation the API description secures, the
/// status it answered a caller without credentials. A 2xx is an operation that answered without them.
/// </summary>
public sealed record AuthEnforcementReport(IReadOnlyList<AuthEnforcementEntry> Entries, string? NotProbed = null)
{
    public IReadOnlyList<AuthEnforcementEntry> Answered => [.. Entries.Where(e => e.AnsweredAnonymously)];
}

/// <summary>One probed operation: the declared method and path, the URL sent and the status it answered (0 = no answer).</summary>
public sealed record AuthEnforcementEntry(string Method, string Path, string Url, int Status)
{
    public bool AnsweredAnonymously => Status is >= 200 and < 300;
}
