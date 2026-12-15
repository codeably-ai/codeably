using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Tests.Server.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80a: the MCP authority with A2A waiting no time, and a switch a case turns A2A off with.</summary>
public sealed class A2aFixture : McpAuthorityFixture
{
    public bool Enabled { get; set; } = true;

    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        services.RemoveAll<DialogueGlobalConfig>();
        services.AddTransient(_ => new DialogueGlobalConfig { DashboardUrl = DashboardUrl, A2aWaitSeconds = 0, A2aEnabled = Enabled });
    };
}
