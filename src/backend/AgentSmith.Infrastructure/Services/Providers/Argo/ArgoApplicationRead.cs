using System.Text.Json.Nodes;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Infrastructure.Services.Providers.Argo;

/// <summary>2026-11-23-c81ec: an Application's JSON as Argo CD's API answers it, read into its sync, health and last
/// operation; anything absent reads null. 2026-12-10-0bcea: also its source, the Application managing it (the tracking
/// label app.kubernetes.io/instance, else the annotation argocd.argoproj.io/tracking-id up to its ':') and the messages of
/// its status.conditions.</summary>
public static class ArgoApplicationRead
{
    public static ArgoApplicationState From(JsonNode application)
    {
        ArgumentNullException.ThrowIfNull(application);
        var status = application["status"];
        return new ArgoApplicationState(
            Text(status?["sync"]?["status"]), Text(status?["health"]?["status"]), Text(status?["health"]?["message"]),
            Text(status?["operationState"]?["phase"]), Text(status?["operationState"]?["message"]))
        {
            Parent = Parent(application["metadata"]),
            SourceRepoUrl = Text(application["spec"]?["source"]?["repoURL"]),
            SourcePath = Text(application["spec"]?["source"]?["path"]),
            ConditionMessage = Conditions(status?["conditions"]),
        };
    }

    private static string? Parent(JsonNode? metadata)
    {
        if (Text(metadata?["labels"]?["app.kubernetes.io/instance"]) is { } label) return label;
        return Text(metadata?["annotations"]?["argocd.argoproj.io/tracking-id"]) is { } id && id.IndexOf(':') is var colon and > 0
            ? id[..colon] : null;
    }

    private static string? Conditions(JsonNode? conditions)
    {
        if (conditions is not JsonArray all) return null;
        var said = all.Select(c => (Type: Text(c?["type"]), Message: Text(c?["message"])))
            .Where(c => c.Message is not null).Select(c => c.Type is null ? c.Message! : $"{c.Type}: {c.Message}").ToList();
        return said.Count == 0 ? null : string.Join("; ", said);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;
}
