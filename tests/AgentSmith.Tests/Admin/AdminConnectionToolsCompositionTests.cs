using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Commands;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Admin;

/// <summary>2026-12-09-44e4a: the server composition offers read_connection_repos with the dashboard API, and without it does not.</summary>
[Trait("TestProcess", "env-3")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class AdminConnectionToolsCompositionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdminToolSurface_ReadConnectionRepos_IsOfferedOnlyWithTheDashboardApi(bool dashboard)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
        ServerCompositionBuilder.ConfigureServices(services, "agentsmith.yml");
        if (dashboard) services.AddDashboardApi();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var names = scope.ServiceProvider.GetRequiredService<IAdminToolSurface>().Tools(new PipelineContext()).Select(t => t.Name);

        if (dashboard) names.Should().Contain("read_connection_repos");
        else names.Should().NotContain("read_connection_repos");
    }
}
