using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-15-4d80a: codeably as an A2A 1.0 agent — its Agent Card (anonymous, at the well-known path and under /api)
/// and the JSON-RPC endpoint /api/a2a, which needs dialog.write in at least one project, as MCP talk does: each act goes
/// through the conversation route it reaches, which checks its own project. Mapped inside the dashboard API.
/// </summary>
internal static class A2aHostExtensions
{
    internal static IServiceCollection AddA2aHost(this IServiceCollection services)
    {
        services.AddSingleton<A2aTaskComposer>().AddSingleton<A2aConversationTasks>().AddSingleton<A2aAgentCard>()
            .AddSingleton<A2aDispatcher>().AddSingleton<A2aMessageSender>()
            .AddSingleton<IA2aMethod, A2aSendMessage>().AddSingleton<IA2aMethod, A2aGetTask>()
            .AddSingleton<IA2aMethod, A2aListTasks>().AddSingleton<IA2aMethod, A2aCancelTask>()
            // 2026-12-15-4d80b: streaming and subscription over the conversation's view, polled per stream.
            .AddSingleton<IA2aStreamClock, A2aStreamClock>().AddSingleton<A2aTaskStream>()
            .AddSingleton<IA2aStreamingMethod, A2aSendStreamingMessage>().AddSingleton<IA2aStreamingMethod, A2aSubscribeToTask>();
        return services;
    }

    internal static WebApplication MapA2aEndpoints(this WebApplication app)
    {
        foreach (var path in new[] { A2aAgentCard.WellKnownPath, A2aAgentCard.CardPath })
            app.MapGet(path, ReadCard).ExcludeFromDescription()
                .Anonymous("an A2A client reads what this agent offers and how to sign in before it holds a token");
        // dialog.write held in any one project admits the endpoint; each conversation route checks its own project.
        app.MapPost(A2aAgentCard.EndpointPath, (HttpContext http, A2aDispatcher dispatcher) => dispatcher.HandleAsync(http))
            .Needs(Permissions.DialogWrite).InProject(ProjectFrom.ToolCalls).ExcludeFromDescription();
        return app;
    }

    private static IResult ReadCard(HttpContext http, A2aAgentCard card) =>
        card.Of((http.RequestServices.GetService<DialogueGlobalConfig>() ?? new DialogueGlobalConfig()).A2aEnabled) is { } document
            ? Results.Json(document, A2aJson.Options)
            : Results.NotFound();
}
