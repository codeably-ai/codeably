using AgentSmith.Contracts.Models.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: the MCP authority with talk waiting no time, so a call answers at once whatever the turn does.</summary>
public sealed class McpTalkFixture : McpAuthorityFixture
{
    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        services.RemoveAll<DialogueGlobalConfig>();
        services.AddTransient(_ => new DialogueGlobalConfig { DashboardUrl = DashboardUrl, McpTalkWaitSeconds = 0 });
    };
}
