using AgentSmith.Server.Services.Diagnostics;

namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>2026-12-06-6e96a: one platform's webhook signal — a signing secret configured, the last delivery received.</summary>
public sealed record WebhookOverviewView(string Platform, bool SecretConfigured, DateTimeOffset? LastReceivedAt)
{
    public static WebhookOverviewView Map(WebhookStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return new WebhookOverviewView(status.Platform, status.SecretConfigured, status.LastReceivedUtc);
    }
}
