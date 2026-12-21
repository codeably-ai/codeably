namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: a data layer answer — the value, or the sentence naming the rule, the value and the key that
/// refused it.</summary>
public sealed record DataAnswer<T>(T? Value, string? Refusal = null, DataRefusalKind? Kind = null)
    where T : class
{
    public bool IsAnswered => Refusal is null;

    public static DataAnswer<T> Refused(DataRefusalKind kind, string reason) => new(null, reason, kind);
}
