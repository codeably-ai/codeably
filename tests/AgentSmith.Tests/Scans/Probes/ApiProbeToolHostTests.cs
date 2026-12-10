using AgentSmith.Application.Services.Tools;
using FluentAssertions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: api_request answers the master with the exchange it sent, or with the refusal's reason.</summary>
public sealed class ApiProbeToolHostTests
{
    [Fact]
    public async Task ApiRequest_ARead_ReturnsTheExchange()
    {
        var (probe, _) = ApiProbeDoubles.Create();
        var host = new ApiProbeToolHost(probe, ApiProbeDoubles.Pipeline());

        var answer = await host.ApiRequest("GET", "/api/role");

        answer.Should().StartWith("GET https://api.test:8443/api/role as anonymous → HTTP 200").And.EndWith("ok");
    }

    [Fact]
    public async Task ApiRequest_AWriteWithoutAllowWrites_IsRefusedNamingTheFlag()
    {
        var (probe, server) = ApiProbeDoubles.Create();
        var host = new ApiProbeToolHost(probe, ApiProbeDoubles.Pipeline());

        var answer = await host.ApiRequest("DELETE", "/api/role/1");

        answer.Should().StartWith("Refused: ").And.Contain("--allow-writes");
        server.Seen.Should().BeEmpty();
    }
}
