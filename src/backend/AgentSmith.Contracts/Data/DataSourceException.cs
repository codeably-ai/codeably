namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: a connector could not answer — the source refused, timed out or is unreachable. Its message
/// names the connection and what failed, never a credential.</summary>
public sealed class DataSourceException(string message, Exception? inner = null) : Exception(message, inner);
