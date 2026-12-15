using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Mcp;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the Agent Card at /.well-known/agent-card.json and /api/a2a/agent-card.json — one skill, Work it
/// out, over JSON-RPC at {dialogue.dashboard_url}/api/a2a; a bearer token always, and OpenID Connect discovery when an
/// authority is configured. No dashboard_url, or A2A switched off, is no card. Read on every call, as the MCP document
/// is. The card is anonymous, so its version is the release alone, never the build's revision.
/// </summary>
internal sealed class A2aAgentCard(McpResourceMetadata address, TokenAuthorityConfig auth, BuildIdentity build)
{
    internal const string EndpointPath = "/api/a2a";
    internal const string CardPath = "/api/a2a/agent-card.json";
    internal const string WellKnownPath = "/.well-known/agent-card.json";
    internal const string Unreleased = "unreleased";

    private const string Description =
        "codeably turns a request in plain language into software work for the projects it is set up with: it reads the "
        + "project's code and tickets, asks what it needs to know, and drafts a spec, an epic, tickets or a bug report, "
        + "which it files in the project's tracker once approved.";

    private static readonly string[] Modes = ["text/plain", "application/json"];

    /// <summary>The card, or null when A2A is off or no dashboard_url is set. 2026-12-15-4d80c: <paramref name="push"/>
    /// declares push notifications (dialogue.a2a_push_enabled and a master key).</summary>
    public A2aAgentCardDocument? Of(bool enabled, bool push = false) =>
        enabled && address.PublicAddress() is { } dashboard ? Card(dashboard, push) : null;

    private A2aAgentCardDocument Card(string dashboard, bool push)
    {
        var (schemes, requirements) = Security();
        return new A2aAgentCardDocument("codeably", Description,
            [new A2aAgentInterface($"{dashboard}{EndpointPath}", "JSONRPC", A2aVersion.Served)],
            build.Version ?? Unreleased, new A2aAgentCapabilities(Streaming: true, PushNotifications: push),
            schemes, requirements, Modes, Modes, [A2aWorkItOutSkill.Skill]);
    }

    private (JsonObject Schemes, JsonArray Requirements) Security()
    {
        var schemes = new JsonObject { ["bearer"] = Scheme("httpAuthSecurityScheme", "scheme", "Bearer") };
        var requirements = new JsonArray(Requirement("bearer"));
        if (!auth.IsUsable) return (schemes, requirements);
        schemes["oidc"] = Scheme("openIdConnectSecurityScheme", "openIdConnectUrl",
            $"{auth.Authority!.TrimEnd('/')}/.well-known/openid-configuration");
        requirements.Add(Requirement("oidc"));
        return (schemes, requirements);
    }

    private static JsonObject Scheme(string kind, string field, string value) =>
        new() { [kind] = new JsonObject { [field] = value } };

    private static JsonObject Requirement(string scheme) =>
        new() { ["schemes"] = new JsonObject { [scheme] = new JsonObject { ["list"] = new JsonArray() } } };
}
