using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: A2A's TaskPushNotificationConfig as this host answers it — id, task, url and the authentication
/// scheme. Never the credentials or the token: they are sealed in the vault and go out only on a POST to the webhook.
/// </summary>
internal sealed record A2aPushConfigAnswer(string Id, string TaskId, string Url, A2aPushAuthentication? Authentication)
{
    public static A2aPushConfigAnswer Of(A2aPushTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(target.ConfigId, target.DialogId, target.Url, target.Scheme is { } scheme ? new A2aPushAuthentication(scheme) : null);
    }
}

/// <summary>2026-12-15-4d80c: A2A's AuthenticationInfo as answered — the scheme alone.</summary>
internal sealed record A2aPushAuthentication(string Scheme);

/// <summary>2026-12-15-4d80c: ListTaskPushNotificationConfigs' result; nextPageToken is empty on the last page.</summary>
internal sealed record A2aPushConfigList(IReadOnlyList<A2aPushConfigAnswer> Configs, string NextPageToken);
