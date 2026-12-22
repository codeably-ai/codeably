namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: a data layer answer — the value, or the sentence naming the rule, the value and the key that
/// refused it. Review fix 2026-12-21 (09b1b): <see cref="Code"/>, the connector's structured refusal code, when it set one.</summary>
public sealed record DataAnswer<T>(T? Value, string? Refusal = null, DataRefusalKind? Kind = null, string? Code = null)
    where T : class
{
    public bool IsAnswered => Refusal is null;

    public static DataAnswer<T> Refused(DataRefusalKind kind, string reason, string? code = null) => new(null, reason, kind, code);
}
