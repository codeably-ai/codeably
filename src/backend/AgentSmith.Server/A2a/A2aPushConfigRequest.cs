using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: a TaskPushNotificationConfig as read — CreateTaskPushNotificationConfig's params, or a send's
/// configuration.taskPushNotificationConfig: its id (none: one is minted), task, url, token and authentication {scheme,
/// credentials}. The scheme is an HTTP token and the secret values hold no control character, so neither can split the
/// header it goes into; a scheme comes with its credentials; every field fits its column. The values are held redacted.
/// </summary>
internal sealed partial record A2aPushConfigRequest(
    string? Id, string? TaskId, string Url, string? Scheme, SecretInput? Credentials, SecretInput? Token)
{
    public static A2aPushConfigRequest Read(JsonObject node, string field)
    {
        ArgumentNullException.ThrowIfNull(node);
        var id = Fit(A2aParams.Text(node, "id", $"{field}.id"), A2aPushColumns.Id, $"{field}.id");
        var url = A2aParams.Text(node, "url", $"{field}.url") ?? throw A2aErrors.Params($"{field}.url is required: the https address to POST the task's updates to.");
        var authentication = A2aParams.Object(node, "authentication", $"{field}.authentication");
        var scheme = A2aParams.Text(authentication, "scheme", $"{field}.authentication.scheme");
        if (authentication is not null && (scheme is null || scheme.Length > A2aPushColumns.Scheme || !HttpToken().IsMatch(scheme)))
            throw A2aErrors.Params($"{field}.authentication.scheme is an HTTP authentication scheme such as Bearer, at most {A2aPushColumns.Scheme} characters.");
        var credentials = Secret(authentication, "credentials", $"{field}.authentication.credentials");
        if (scheme is not null && credentials is null)
            throw A2aErrors.Params($"{field}.authentication.credentials is required with a scheme: they go into the webhook's Authorization header.");
        return new A2aPushConfigRequest(id, A2aParams.Text(node, "taskId", $"{field}.taskId"), url, scheme, credentials,
            Secret(node, "token", $"{field}.token"));
    }

    private static string? Fit(string? text, int width, string field) => text is null || text.Length <= width ? text
        : throw A2aErrors.Params($"{field} is at most {width} characters.");

    private static SecretInput? Secret(JsonObject? node, string name, string field)
    {
        var text = A2aParams.Text(node, name, field);
        if (text is null) return null;
        return text.Any(char.IsControl) ? throw A2aErrors.Params($"{field} holds no line break or other control character.") : new SecretInput(text);
    }

    [GeneratedRegex("^[A-Za-z0-9!#$%&'*+.^_`|~-]+$")]
    private static partial Regex HttpToken();
}
