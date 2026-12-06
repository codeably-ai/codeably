namespace AgentSmith.Server.Services.Diagnostics;

/// <summary>
/// 2026-12-06-6e96a: the webhook signal per platform — a signing secret configured, the last delivery received. The
/// diagnostics snapshot and the config overview both read it here.
/// </summary>
public interface IWebhookStatusReader
{
    Task<IReadOnlyList<WebhookStatus>> ReadAsync(CancellationToken cancellationToken);
}
