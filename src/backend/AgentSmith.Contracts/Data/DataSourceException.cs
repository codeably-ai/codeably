namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: a connector could not answer — the source refused, timed out or is unreachable. Its message
/// names the connection and what failed, never a credential. Review fix 2026-12-21 (09b1b): <see cref="Code"/> is the
/// structured refusal code a connector sets when a caller must recognise the refusal, never matched in the message.</summary>
public sealed class DataSourceException(string message, Exception? inner = null, string? code = null) : Exception(message, inner)
{
    public string? Code { get; } = code;
}
