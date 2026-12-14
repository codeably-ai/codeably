namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-14-666cd: one of a PoC's variables as its states read it — the name, whether it is a secret, who set it
/// and when, and whether its value opens (a plain one always does). Never the value.</summary>
public sealed record PocVariableState(string Name, bool Secret, string SetBy, DateTimeOffset SetAt, bool Readable);
