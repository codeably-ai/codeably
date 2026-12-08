namespace AgentSmith.Server.Services.Pocs.Publish;

/// <summary>2026-12-07-77d3c: what Publish names — the commit on the PoC's branch (absent: the branch head, which the run
/// resolves) and an address, which only a PoC without one yet could take (none today: a PoC took its address at import or,
/// with 77d3f, at shape).</summary>
internal sealed record PocPublishRequest(string? Commit, string? Address);
