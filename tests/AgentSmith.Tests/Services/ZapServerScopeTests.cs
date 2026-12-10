using System.Text.Json.Nodes;
using AgentSmith.Infrastructure.Services.Zap;
using FluentAssertions;

namespace AgentSmith.Tests.Services;

/// <summary>2026-12-10-0e50a: ZAP scans the servers a description names, so every one is put on the target.</summary>
public sealed class ZapServerScopeTests
{
    private static JsonObject Inject(string spec, string target) =>
        JsonNode.Parse(ZapArgumentBuilder.InjectServerUrl(spec, target))!.AsObject();

    private static IEnumerable<string> Servers(JsonObject doc) =>
        doc["servers"]!.AsArray().Select(s => s!["url"]!.GetValue<string>());

    [Fact]
    public void AbsoluteServerOnAnotherHost_KeepsItsPathOnTheTarget()
    {
        var doc = Inject("""{"openapi":"3.0.1","servers":[{"url":"https://prod.example.com/api"}],"paths":{}}""",
            "https://localhost:49190");

        Servers(doc).Should().Equal("https://localhost:49190/api");
        doc["paths"].Should().NotBeNull("the rest of the description is kept");
    }

    [Fact]
    public void RelativeServer_IsJoinedToATargetWithAPath()
    {
        var doc = Inject("""{"openapi":"3.0.1","servers":[{"url":"/api"}]}""", "https://h/v1");

        Servers(doc).Should().Equal("https://h/v1/api");
    }

    [Fact]
    public void NoServers_MeansTheTarget()
    {
        var doc = Inject("""{"openapi":"3.0.1","paths":{}}""", "https://h:8443");

        Servers(doc).Should().Equal("https://h:8443");
    }

    [Fact]
    public void TemplatedAndDuplicateServers_EndAsOneServerOnTheTarget()
    {
        var doc = Inject(
            """{"openapi":"3.0.1","servers":[{"url":"{scheme}://{host}/api"},{"url":"https://other.example/api"}]}""",
            "http://h");

        Servers(doc).Should().Equal("http://h/api");
    }

    [Fact]
    public void Swagger2_HostSchemesAndBasePathBecomeTheTargets()
    {
        var doc = Inject("""{"swagger":"2.0","host":"prod.example.com","schemes":["https"],"basePath":"/api","paths":{}}""",
            "http://h:8080");

        doc["host"]!.GetValue<string>().Should().Be("h:8080");
        doc["schemes"]!.AsArray().Select(s => s!.GetValue<string>()).Should().Equal("http");
        doc["basePath"]!.GetValue<string>().Should().Be("/api");
        doc.ContainsKey("servers").Should().BeFalse("Swagger 2.0 does not read servers");
    }

    [Fact]
    public void Swagger2_TargetPathPrecedesTheBasePath()
    {
        var doc = Inject("""{"swagger":"2.0","basePath":"/api"}""", "https://h/v1");

        doc["basePath"]!.GetValue<string>().Should().Be("/v1/api");
    }

    [Fact]
    public void NotJson_IsPassedThrough()
    {
        const string yaml = "openapi: 3.0.1\nservers:\n  - url: https://prod.example.com\n";

        ZapArgumentBuilder.InjectServerUrl(yaml, "https://h").Should().Be(yaml);
    }
}
