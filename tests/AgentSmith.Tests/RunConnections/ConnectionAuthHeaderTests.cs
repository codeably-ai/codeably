using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.RunConnections;

/// <summary>2026-12-21-428a: the secret header's rule, and the studio write that applies it and clears it off any type but mcp.</summary>
public sealed class ConnectionAuthHeaderTests
{
    [Theory]
    [InlineData("Host")]
    [InlineData("cookie")]
    [InlineData("Connection")]
    [InlineData("Transfer-Encoding")]
    [InlineData("Proxy-Authorization")]
    [InlineData("Mcp-Session-Id")]
    [InlineData("Accept")]
    public void ConnectionAuthHeader_Host_Refused(string header) =>
        ConnectionAuthHeader.Refusal("argocd", header).Should().Contain("mcp_servers.argocd.auth_header");

    [Fact]
    public void ConnectionAuthHeader_ContentType_Refused() =>
        ConnectionAuthHeader.Refusal("argocd", "Content-Type").Should().Contain("mcp_servers.argocd.auth_header");

    [Theory]
    [InlineData("X Token")]
    [InlineData("X-Token:")]
    [InlineData("X-Tökén")]
    public void ConnectionAuthHeader_NotAToken_Refused(string header) =>
        ConnectionAuthHeader.Refusal("argocd", header).Should().Contain("mcp_servers.argocd.auth_header");

    [Theory]
    [InlineData("X-Grafana-Service-Account-Token")]
    [InlineData("x-argocd-api-token")]
    [InlineData("Authorization")]
    [InlineData(null)]
    [InlineData("  ")]
    public void ConnectionAuthHeader_XGrafanaToken_Accepted(string? header) =>
        ConnectionAuthHeader.Refusal("grafana", header).Should().BeNull();

    [Fact]
    public void McpServerEntityMapping_AuthHeader_RoundTrips()
    {
        var raw = Write(ConnectionDoubles.Grafana() with { AuthHeader = " X-Grafana-Service-Account-Token " });

        raw.AuthHeader.Should().Be("X-Grafana-Service-Account-Token");
        McpServerEntityMapping.ToEntity("grafana", raw).AuthHeader.Should().Be("X-Grafana-Service-Account-Token");
        Write(ConnectionDoubles.Grafana() with { AuthHeader = "" }).AuthHeader.Should().BeNull();
    }

    [Fact]
    public void McpServerEntityMapping_NonMcpType_Cleared() =>
        Write(ConnectionDoubles.Grafana() with { Type = ConnectionTypes.Database, Provider = "postgres", AuthHeader = "X-Token" })
            .AuthHeader.Should().BeNull();

    [Fact]
    public void McpServerEntityMapping_RefusedHeader_RefusedNamingTheKey() =>
        FluentActions.Invoking(() => Write(ConnectionDoubles.Grafana() with { AuthHeader = "Host" }))
            .Should().Throw<ConfigurationException>().WithMessage("*mcp_servers.grafana.auth_header*");

    private static RawMcpServerEntry Write(McpServerEntity entity) =>
        McpServerEntityMapping.Apply(entity, null, new ConfigCatalog() with { Secrets = [new SecretEntity("GRAFANA_TOKEN")] });
}
