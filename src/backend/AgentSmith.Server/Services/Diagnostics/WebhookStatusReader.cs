using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Diagnostics;

/// <summary>
/// 2026-12-06-6e96a: builds each platform's webhook status from the configured signing secrets and the delivery tracker's
/// last-seen times. Extracted from <see cref="ConnectionDiagnosticsService"/>, which reads it from here.
/// </summary>
internal sealed class WebhookStatusReader(
    AgentSmithConfig config, IWebhookDeliveryTracker webhookTracker, IWebhookSecretResolver secretResolver) : IWebhookStatusReader
{
    public async Task<IReadOnlyList<WebhookStatus>> ReadAsync(CancellationToken cancellationToken)
    {
        var lastSeen = await webhookTracker.GetLastSeenAsync(cancellationToken);
        return secretResolver.ResolveAll(config)
            .Select(source => new WebhookStatus(
                source.Platform,
                source.IsConfigured,
                lastSeen.TryGetValue(source.Platform, out var timestamp) ? timestamp : null))
            .ToList();
    }
}
