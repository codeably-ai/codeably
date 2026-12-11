using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Security;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-9801c: the work-it-out MCP endpoint, /api/mcp/work-it-out — the same host, invoker and renderer as
/// /api/mcp, serving one tool, talk, and instructions saying what codeably can do for the caller. It needs
/// dialog.write in at least one project, the permission of the conversation routes talk calls.
/// </summary>
internal static class McpWorkItOutHostExtensions
{
    internal const string EndpointPath = "/api/mcp/work-it-out";

    internal static IServiceCollection AddWorkItOutTools(this IServiceCollection services)
    {
        services.AddSingleton<TalkRequestReader>().AddSingleton<TalkViewReader>().AddSingleton<TalkRoutes>()
            .AddSingleton<TalkTurnWait>().AddSingleton<TalkAnswer>()
            .AddSingleton<Services.SpecDialog.TurnMilestoneReader>(); // 2026-12-11-470dc
        services.AddKeyedSingleton<IMcpToolDefinition, TalkTool>(McpCatalogKey.WorkItOut)
            .AddKeyedSingleton<IMcpToolHandler, TalkCaller>(McpCatalogKey.WorkItOut);
        services.AddKeyedSingleton(McpCatalogKey.WorkItOut, (sp, key) => new McpToolCatalog(
            sp.GetKeyedServices<IMcpToolDefinition>(key), sp.GetKeyedServices<IMcpToolHandler>(key), TalkInstructions.Text));
        return services;
    }

    internal static WebApplication MapMcpWorkItOutEndpoint(this WebApplication app)
    {
        // dialog.write held in any one project admits the endpoint; each conversation route checks its own project.
        app.MapMcp(EndpointPath).Needs(Permissions.DialogWrite).InProject(ProjectFrom.ToolCalls)
            .ExcludeFromDescription().WithMetadata(new McpCatalogKey(McpCatalogKey.WorkItOut));
        app.MapMcpManifest(EndpointPath, McpCatalogKey.WorkItOut, Permissions.DialogWrite, anyProject: true);
        return app;
    }
}
