using AgentSmith.Tests.TestSupport;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the Agent Card carries every field A2A 1.0 requires — one JSONRPC interface at
/// {dashboard_url}/api/a2a in protocol version 1.0, the build version, the input and output modes, a skill with tags —
/// declares streaming (2026-12-15-4d80b) and push only when offered (2026-12-15-4d80c), a bearer scheme always and OIDC with an authority; no dashboard_url or A2A off is
/// no card.
/// </summary>
public sealed class A2aAgentCardTests
{
    private const string Authority = "https://login.example.test/tenant/v2.0";

    [Fact]
    public void Card_CarriesEveryRequiredField()
    {
        var card = Json(Card(Authority, "https://dashboard.example.test/").Of(enabled: true)!);

        card["name"]!.GetValue<string>().Should().Be("codeably");
        card["description"]!.GetValue<string>().Should().NotBeEmpty();
        card["version"]!.GetValue<string>().Should().Be("0.271.0");
        var face = card["supportedInterfaces"]!.AsArray().Single()!;
        face["url"]!.GetValue<string>().Should().Be("https://dashboard.example.test/api/a2a");
        face["protocolBinding"]!.GetValue<string>().Should().Be("JSONRPC");
        face["protocolVersion"]!.GetValue<string>().Should().Be("1.0");
        Strings(card["defaultInputModes"]).Should().Equal("text/plain", "application/json");
        Strings(card["defaultOutputModes"]).Should().Equal("text/plain", "application/json");
        var skill = card["skills"]!.AsArray().Single()!;
        skill["id"]!.GetValue<string>().Should().Be("work-it-out");
        Strings(skill["tags"]).Should().NotBeEmpty();
        JsonNode.DeepEquals(card["capabilities"], JsonNode.Parse("""{"streaming": true, "pushNotifications": false}"""))
            .Should().BeTrue();
    }

    [Fact]
    public void Card_PushOffered_DeclaresPushNotifications() =>
        Json(Card(Authority, "https://dashboard.example.test").Of(enabled: true, push: true)!)["capabilities"]!["pushNotifications"]!
            .GetValue<bool>().Should().BeTrue();

    [Fact]
    public void Card_WithAnAuthority_OffersBearerAndOidcAndRequiresThem()
    {
        var card = Json(Card(Authority, "https://dashboard.example.test").Of(enabled: true)!);

        card["securitySchemes"]!["bearer"]!["httpAuthSecurityScheme"]!["scheme"]!.GetValue<string>().Should().Be("Bearer");
        card["securitySchemes"]!["oidc"]!["openIdConnectSecurityScheme"]!["openIdConnectUrl"]!.GetValue<string>()
            .Should().Be($"{Authority}/.well-known/openid-configuration");
        card["securityRequirements"]!.AsArray().Select(r => r!["schemes"]!.AsObject().Single().Key)
            .Should().Equal("bearer", "oidc");
    }

    [Fact]
    public void Card_WithoutAnAuthority_OffersTheBearerSchemeAlone()
    {
        var card = Json(Card(null, "https://dashboard.example.test").Of(enabled: true)!);

        card["securitySchemes"]!.AsObject().Select(s => s.Key).Should().Equal("bearer");
        card["securityRequirements"]!.AsArray().Should().ContainSingle();
    }

    [Fact]
    public void Card_WithoutAReleaseVersion_SaysUnreleasedAndNeverTheRevision()
    {
        var card = Json(Card(Authority, "https://dashboard.example.test", new BuildIdentity("abc123def", null)).Of(enabled: true)!);

        card["version"]!.GetValue<string>().Should().Be("unreleased");
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("https://dashboard.example.test", false)]
    public void Card_WithoutADashboardUrlOrSwitchedOff_IsNone(string? dashboardUrl, bool enabled) =>
        Card(Authority, dashboardUrl).Of(enabled).Should().BeNull();

    private static A2aAgentCard Card(string? authority, string? dashboardUrl, BuildIdentity? build = null)
    {
        var config = ProjectScopeUnderTest.Configured();
        config.Dialogue.DashboardUrl = dashboardUrl;
        var auth = new TokenAuthorityConfig { Authority = authority };
        return new A2aAgentCard(new McpResourceMetadata(auth, new ProjectScopeUnderTest.FixedLoader(config),
            new ServerContext("agentsmith.yml"), DashboardAddressRig.None), auth, build ?? new BuildIdentity("abc", "0.271.0"));
    }

    private static JsonObject Json(A2aAgentCardDocument card) =>
        JsonSerializer.SerializeToNode(card, A2aJson.Options)!.AsObject();

    private static IEnumerable<string> Strings(JsonNode? array) => array!.AsArray().Select(n => n!.GetValue<string>());
}
