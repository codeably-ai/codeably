using AgentSmith.Contracts.Models.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>2026-12-11-470dd: the MCP authority with talk waiting two seconds, so a call on a running turn reads it while
/// the client's stream is open.</summary>
public sealed class McpTalkProgressFixture : McpAuthorityFixture
{
    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        services.RemoveAll<DialogueGlobalConfig>();
        services.AddTransient(_ => new DialogueGlobalConfig { DashboardUrl = DashboardUrl, McpTalkWaitSeconds = 2 });
    };
}
