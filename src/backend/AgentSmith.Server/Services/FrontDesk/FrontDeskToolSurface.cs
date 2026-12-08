using System.ComponentModel;
using AgentSmith.Application.Services.FrontDesk;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Server.Services.ChatThreads;
using Microsoft.Extensions.AI;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: the front desk's tools — the operator MCP tools labelled Read whose every route is a GET and that
/// the linked person may use, called as that person, each result masked against every configured credential and cut at
/// dialogue.admin_result_max_chars like the admin assistant's; and open_conversation, the one act, through the opener.
/// Merging, cancelling, closing or deploying is not among them: those happen inside the conversation.
/// </summary>
internal sealed class FrontDeskToolSurface(
    IChatToolCalls calls, ChatConversationOpener opener, AdminReadMask mask, AdminReadSettings settings) : IFrontDeskToolSurface
{
    public IList<AITool> Tools(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        if (!pipeline.TryGet<FrontDeskCaller>(ContextKeys.FrontDeskCaller, out var caller) || caller is null) return [];
        var reads = calls.ReadToolsFor(caller.Person)
            .Select(tool => new BoundedResultTool(new MaskedResultTool(new FrontDeskReadFunction(tool, caller.Person, calls), mask), settings.Chars));
        return [.. reads, OpenConversation(caller)];
    }

    private AIFunction OpenConversation(FrontDeskCaller caller) => AIFunctionFactory.Create(
        ([Description("The project the conversation is in, as the read tools name it.")] string project,
         [Description("The ticket it is about, when the person named one.")] string? ticket_id,
         CancellationToken ct) =>
            opener.OpenNowAsync(caller.Thread, caller.Person, project, ticket_id, caller.Words, caller.IsDirectMessage, ct),
        "open_conversation",
        "Opens a Work it out conversation in a project, as the person who wrote here, with what they wrote here as its "
        + "first message; this thread then shows it. Use it when they want to discuss, change, build, fix or file something. "
        + "For a question about codeably's own configuration or a change to it (agents, models, trackers, connections, "
        + "repositories, settings, secret names) pass project "
        + $"\"{InstallationScope.Name}\" and no ticket: that opens the codeably admin conversation, which reads and changes "
        + "the configuration."); // 2026-12-07-a771a, 2026-12-08-335a: questions too
}
