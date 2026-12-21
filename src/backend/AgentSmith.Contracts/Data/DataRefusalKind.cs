namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: why a read was not answered — the caller may not read this connection, the query breaks a
/// rule of its slice, or the source failed.</summary>
public enum DataRefusalKind
{
    Forbidden,
    Invalid,
    Failed,
}
