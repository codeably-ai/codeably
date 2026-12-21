namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-20-7534e: one person in a PoC's audience — <see cref="Key"/> stays the same for as long as the person is
/// in it ('maker:&lt;sub&gt;' for a maker, 'viewer:&lt;row id&gt;' for a viewer, whose sub may be pinned later), and their name.</summary>
public sealed record PocAudienceMember(string Key, string Name);
