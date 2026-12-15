using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: answers talk, the work-it-out endpoint's one tool. A message goes into a Work it out conversation — opened on a
/// project by the first call — over the route the dashboard posts to, marked as the agent surface; talk then waits for
/// the turn up to dialogue.mcp_talk_wait_seconds and answers codeably's reply as plain text. A decision on an offered
/// draft travels the same route as the card's button, the caller as the decider.
/// </summary>
internal sealed class TalkCaller(
    TalkRequestReader requests, TalkRoutes routes, TalkTurnWait wait, TalkAnswer answers, McpResultRenderer renderer,
    Services.SpecDialog.TurnMilestoneReader milestones)
    : IMcpToolHandler
{
    internal const string ToolName = "talk";

    private static readonly IReadOnlyDictionary<string, JsonElement> Empty = new Dictionary<string, JsonElement>();

    public string Name => ToolName;

    public async Task<CallToolResult> CallAsync(
        HttpContext caller, RequestContext<CallToolRequestParams> context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (request, refusal) = requests.Read(context.Params?.Arguments?.AsReadOnly() ?? Empty);
        if (request is null) return renderer.Refusal(refusal!);
        try
        {
            var progress = new TalkProgress(context, milestones, request.Since); // 2026-12-11-470dd
            return await TalkAsync(request, caller.Request.Headers[HeaderNames.Authorization].ToString(),
                WaitSecondsOf(caller), progress, cancellationToken);
        }
        catch (TalkRouteRefusedException refused)
        {
            return renderer.Refusal(refused.Message);
        }
    }

    private async Task<CallToolResult> TalkAsync(
        TalkRequest request, string authorization, int seconds, TalkProgress progress, CancellationToken ct)
    {
        var conversation = request.Conversation ?? Mint();
        var before = await routes.ReadAsync(conversation, authorization, ct);
        if (Refusal(request, conversation, before) is { } refusal) return renderer.Refusal(refusal);
        if (before.LedByPage) return renderer.Plain(answers.TakenOver(conversation)); // 2026-12-11-470db
        TalkMark? sent = null;
        if (request.Says is { } text)
        {
            sent = before.Mark();
            await routes.SayAsync(conversation, text, ProjectOf(request, before), request.Decide?.ProposalId, authorization, ct);
        }
        var last = await CollectAsync(conversation, sent, authorization, seconds, progress, ct);
        return renderer.Plain(last switch
        {
            { } view when view.Closed(sent) => answers.Closed(conversation),
            { } view when view.Settled(sent) => answers.Of(conversation, view, sent),
            { LedByPage: true } => answers.TakenOver(conversation), // 2026-12-11-470db: taken over while talk waited
            { Open: false } => answers.NotOpenYet(conversation, seconds), // 2026-12-07-b471b: a first call, never opened
            // 2026-12-11-470dc: what the turn did since the caller's cursor, and the cursor to pass back.
            _ => answers.StillRunning(conversation, seconds, milestones.Read(last?.Steps ?? [], request.Since), last?.ElapsedSeconds ?? 0),
        });
    }

    // Once the message is accepted, a failed read is not an error: the caller would send it again and start a second turn.
    private async Task<TalkView?> CollectAsync(
        string conversation, TalkMark? sent, string authorization, int seconds, TalkProgress progress, CancellationToken ct)
    {
        try
        {
            return await wait.UntilSettledAsync(async token =>
            {
                var view = await routes.ReadAsync(conversation, authorization, token);
                await progress.ReportAsync(view, token); // each read tells a client with a progressToken what is new
                return view;
            }, sent, TimeSpan.FromSeconds(seconds), ct);
        }
        catch (Exception unread) when (sent is not null && unread is HttpRequestException or JsonException or TalkRouteRefusedException)
        {
            return null;
        }
    }

    private static string? Refusal(TalkRequest request, string conversation, TalkView before) => request switch
    {
        { Conversation: null } when ProjectOf(request, before) is null =>
            $"There is no project {request.Project} you may open a conversation in; you may in: {string.Join(", ", before.Projects)}.",
        { Conversation: not null } when !before.Open =>
            $"There is no open conversation {conversation}; open one with a project and a message.",
        _ => null,
    };

    // The project as the catalog spells it; names compare as configuration names do.
    private static string? ProjectOf(TalkRequest request, TalkView before) =>
        request.Project is null ? null : before.Projects.FirstOrDefault(p => ConfigNames.Comparer.Equals(p, request.Project));

    // The id a page mints: d- and 16 hex digits. 2026-12-15-4d80a: A2A mints a new conversation's id the same way.
    internal static string Mint() => "d-" + Guid.NewGuid().ToString("N")[..16];

    // The store's current dialogue: block, so a change in the settings reaches the next call.
    private static int WaitSecondsOf(HttpContext caller) =>
        Math.Max(0, (caller.RequestServices.GetService<DialogueGlobalConfig>() ?? new DialogueGlobalConfig()).McpTalkWaitSeconds);
}
