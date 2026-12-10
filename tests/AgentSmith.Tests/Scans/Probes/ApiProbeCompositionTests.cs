using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Scans.Probes;
using AgentSmith.Contracts.Commands;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: the real CLI composition holds the probe and its step — a unit test that builds them by hand
/// would not notice a missing registration, and without one the master quietly has no api_request.</summary>
public sealed class ApiProbeCompositionTests
{
    [Fact]
    public void CliComposition_ResolvesTheProbe_TheMasterComposition_AndTheProbeStep()
    {
        using var provider = AgentSmith.Cli.ServiceProviderFactory.Build(configPath: string.Empty, verbose: false, headless: true);

        provider.GetRequiredService<ApiProbe>().Should().BeSameAs(provider.GetRequiredService<ApiProbe>());
        provider.GetRequiredService<MasterToolComposition>().Should().NotBeNull();
        provider.GetRequiredService<ICommandHandler<AuthEnforcementProbeContext>>()
            .Should().BeOfType<AuthEnforcementProbeHandler>();
    }
}
