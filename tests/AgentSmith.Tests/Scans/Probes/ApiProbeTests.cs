using System.Net;
using AgentSmith.Application.Services.Scans.Probes;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: the one way a scan sends a request of its own stays on the target, read-only unless
/// writes are allowed, within the run's bound, and records every exchange without a token in it.</summary>
public sealed class ApiProbeTests
{
    [Fact]
    public async Task SendAsync_APath_IsJoinedToTheTargetAndRecorded()
    {
        var (probe, server) = ApiProbeDoubles.Create();
        var pipeline = ApiProbeDoubles.Pipeline();

        var outcome = await probe.SendAsync(pipeline, new ApiProbeRequest("GET", "/api/role", Query: "page=1"), default);

        outcome.Sent.Should().BeTrue();
        server.Seen.Single().RequestUri!.ToString().Should().Be("https://api.test:8443/api/role?page=1");
        pipeline.Get<List<HttpProbeResult>>(ContextKeys.HttpProbeResults).Single().StatusCode.Should().Be(200);
    }

    [Theory]
    [InlineData("https://other.example/x")]
    [InlineData("//other.example/x")]
    public async Task SendAsync_AUrl_IsRefusedAndNothingIsSent(string path)
    {
        var (probe, server) = ApiProbeDoubles.Create();

        var outcome = await probe.SendAsync(ApiProbeDoubles.Pipeline(), new ApiProbeRequest("GET", path), default);

        outcome.Refusal.Should().Contain("takes a path");
        server.Seen.Should().BeEmpty();
    }

    [Fact]
    public async Task SendAsync_AWriteMethod_IsRefusedUnlessWritesAreAllowed()
    {
        var (probe, server) = ApiProbeDoubles.Create();

        var refused = await probe.SendAsync(ApiProbeDoubles.Pipeline(), new ApiProbeRequest("DELETE", "/api/x/1"), default);
        var sent = await probe.SendAsync(ApiProbeDoubles.Pipeline(allowWrites: true), new ApiProbeRequest("DELETE", "/api/x/1"), default);

        refused.Refusal.Should().Contain("--allow-writes");
        sent.Sent.Should().BeTrue();
        server.Seen.Should().ContainSingle().Which.Method.Should().Be(HttpMethod.Delete);
    }

    [Fact]
    public async Task SendAsync_PastTheRunsBound_IsRefusedNamingValueAndKey()
    {
        var (probe, server) = ApiProbeDoubles.Create();
        var pipeline = ApiProbeDoubles.Pipeline(new ApiScanConfig { MaxProbeRequests = 2 });

        for (var i = 0; i < 2; i++) await probe.SendAsync(pipeline, new ApiProbeRequest("GET", "/a"), default);
        var third = await probe.SendAsync(pipeline, new ApiProbeRequest("GET", "/a"), default);

        third.Refusal.Should().Contain("api_scan.max_probe_requests").And.Contain("(2)").And.Contain("load");
        server.Seen.Should().HaveCount(2);
    }

    [Fact]
    public async Task SendAsync_AsAPersona_SendsItsTokenAndRecordsNoTokenText()
    {
        const string token = "eyJpersona-token-value-1234";
        var (probe, server) = ApiProbeDoubles.Create(_ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent($"{{\"echo\":\"Bearer {token}\"}}") });
        var pipeline = ApiProbeDoubles.Pipeline(sessions: new(StringComparer.OrdinalIgnoreCase) { ["admin"] = token });

        var outcome = await probe.SendAsync(pipeline, new ApiProbeRequest("GET", "/api/me", Persona: "admin"), default);

        server.Seen.Single().Headers.Authorization!.Parameter.Should().Be(token);
        outcome.Result!.ResponseBody.Should().NotContain(token);
        pipeline.Get<List<HttpProbeResult>>(ContextKeys.HttpProbeResults).Single().ResponseBody.Should().NotContain(token);
    }

    [Fact]
    public async Task SendAsync_AnUnknownPersonaOrAHostHeader_IsRefused()
    {
        var (probe, server) = ApiProbeDoubles.Create();
        var pipeline = ApiProbeDoubles.Pipeline();

        (await probe.SendAsync(pipeline, new ApiProbeRequest("GET", "/a", Persona: "admin"), default)).Refusal
            .Should().Contain("no signed-in persona 'admin'");
        (await probe.SendAsync(pipeline, new ApiProbeRequest("GET", "/a",
            Headers: new Dictionary<string, string> { ["Host"] = "other.example" }), default)).Refusal.Should().Contain("Host");
        server.Seen.Should().BeEmpty();
    }

    [Fact]
    public async Task SendAsync_ALongBody_IsCutAtTheConfiguredCharacters()
    {
        var (probe, _) = ApiProbeDoubles.Create(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('x', 50)) });

        var outcome = await probe.SendAsync(ApiProbeDoubles.Pipeline(new ApiScanConfig { ProbeBodyChars = 10 }),
            new ApiProbeRequest("GET", "/a"), default);

        outcome.Result!.ResponseBody.Should().StartWith(new string('x', 10)).And.Contain("40 more characters");
    }
}
