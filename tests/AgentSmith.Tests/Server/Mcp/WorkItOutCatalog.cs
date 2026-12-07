using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-12-06-9801c: the work-it-out catalog as the composition registers it.</summary>
internal static class WorkItOutCatalog
{
    public static McpToolCatalog Composed()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.AspNetCore.Hosting.Server.IServer>(new Talk.LoopbackServer()); // talk's invoker calls it
        services.AddMcpHost();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredKeyedService<McpToolCatalog>(McpCatalogKey.WorkItOut);
    }
}
