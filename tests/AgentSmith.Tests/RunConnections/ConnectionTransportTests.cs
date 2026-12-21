using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.RunConnections;

/// <summary>2026-12-20-7534g: the transport is a closed set; what entries were written with before ('http', nothing) reads as auto.</summary>
public sealed class ConnectionTransportTests
{
    [Theory]
    [InlineData("http", "auto")]
    [InlineData("", "auto")]
    [InlineData(null, "auto")]
    [InlineData("SSE", "sse")]
    [InlineData("streamable_http", "streamable_http")]
    public void McpServerEntity_TransportHttp_ReadsAsAuto(string? written, string read) =>
        ConnectionTransports.Read(written).Should().Be(read);

    [Fact]
    public void Studio_StoredHttpEntry_ReadsAsAuto_AndAnUnknownTransportIsRefusedOnWrite()
    {
        McpServerEntityMapping.ToEntity("grafana", new RawMcpServerEntry { Transport = "http" }).Transport.Should().Be("auto");
        FluentActions.Invoking(() => Write(ConnectionDoubles.Grafana() with { Transport = "stdio" }))
            .Should().Throw<ConfigurationException>().WithMessage("*transport 'stdio'*");
    }

    [Fact]
    public void Studio_Tools_RoundTrip_AndADatabaseKeepsNone()
    {
        Write(ConnectionDoubles.Grafana() with { Tools = ["query_loki", " query_loki "] }).Tools.Should().Equal("query_loki");
        Write(ConnectionDoubles.Grafana() with { Type = ConnectionTypes.Database, Provider = "postgres", Tools = ["x"] }).Tools.Should().BeEmpty();
    }

    private static RawMcpServerEntry Write(McpServerEntity entity) =>
        McpServerEntityMapping.Apply(entity, null, new ConfigCatalog() with { Secrets = [new SecretEntity("GRAFANA_TOKEN")] });
}
