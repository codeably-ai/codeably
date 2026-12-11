using AgentSmith.Server.Services.SpecDialog;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-11-470dd: while talk waits, each new milestone of the turn (<see cref="TurnMilestoneReader"/>) goes to a client
/// that sent a progressToken as notifications/progress — progress = milestones sent so far, message = the milestone —
/// on the call's own response stream, through the server bound to the request. Without a token nothing is sent.
/// Its cursor starts at the call's since, or at the turn's newest step on the first read.
/// </summary>
internal sealed class TalkProgress(RequestContext<CallToolRequestParams> request, TurnMilestoneReader milestones, int? since)
{
    private int? _cursor = since;
    private int _sent;

    public async Task ReportAsync(TalkView view, CancellationToken ct)
    {
        if (request.Params?.ProgressToken is not { } token) return;
        var steps = view.Steps ?? [];
        if (_cursor is null)
        {
            _cursor = steps.Count == 0 ? 0 : steps.Max(s => s.Seq);
            return;
        }
        var done = milestones.Read(steps, _cursor);
        _cursor = done.Cursor;
        foreach (var line in done.Lines)
            await request.Server.NotifyProgressAsync(token, new ProgressNotificationValue { Progress = ++_sent, Message = line }, cancellationToken: ct);
    }
}
