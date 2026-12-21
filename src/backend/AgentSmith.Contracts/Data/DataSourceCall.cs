using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534d: how one connector read runs — under data_layer.query_timeout_seconds, and for a delegated
/// connection with the person's access token (a redacting holder, so no log line or record ever carries it).</summary>
public sealed record DataSourceCall(int TimeoutSeconds, SecretInput? AccessToken = null);
