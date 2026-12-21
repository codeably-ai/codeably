namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534d: a connector refused a checked query by a rule of its type (a mail filter it does not offer, a
/// message outside the slice's folder); the data layer answers it as a refusal of <see cref="Kind"/>.</summary>
public sealed class DataRefusedException(DataRefusalKind kind, string message) : Exception(message)
{
    public DataRefusalKind Kind { get; } = kind;
}
