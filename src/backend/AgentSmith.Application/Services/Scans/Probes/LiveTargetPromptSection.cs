using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Scans.Probes;

/// <summary>
/// 2026-12-10-5c2e: what a scan with a live target may do, stated as facts of this run — the target, the personas it can
/// act as (names only), whether writes are allowed and how many requests are left. The skill used to describe the live
/// target conditionally ("when the run scans a running API"), and a master told what might be true read code only. The
/// numbers come from <see cref="ApiProbe"/>, the one place that enforces them.
/// </summary>
public static class LiveTargetPromptSection
{
    public static string Render(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        if (!ApiProbeToolHost.Applies(pipeline)) return string.Empty;

        var scope = ScanScope.Of(pipeline.Get<string>(ContextKeys.ApiTarget));
        var config = pipeline.TryGet<ApiScanConfig>(ContextKeys.ApiScanConfig, out var c) && c is not null ? c : new ApiScanConfig();
        var sent = ApiProbe.SentCount(pipeline);
        var left = Math.Max(0, config.MaxProbeRequests - sent);
        var personas = ApiProbe.Sessions(pipeline).Keys.Order(StringComparer.OrdinalIgnoreCase).ToList();
        var writes = pipeline.TryGet<bool>(ContextKeys.ApiProbeAllowWrites, out var allow) && allow;

        return new StringBuilder("## This run\n\n")
            .Append($"The API under test is running at {scope.Origin}{scope.BasePath}. `api_request` sends requests to it by path, ")
            .Append("as a persona or anonymously, and records each exchange as evidence the operator sees.\n\n")
            .Append(personas.Count == 0
                ? "- **Personas:** none signed in. Requests go anonymously: you can show what a caller without credentials "
                  + "reaches; authorization between users is shown from the source.\n"
                : $"- **Personas:** {string.Join(", ", personas)}, each signed in, and `anonymous` for no credentials.\n")
            .Append(writes
                ? "- **Writes:** allowed. The operator marked this a test system whose data may change.\n"
                : "- **Writes:** not allowed. GET, HEAD and OPTIONS are sent; other methods are refused.\n")
            .Append($"- **Requests:** {left} of {config.MaxProbeRequests} left")
            .Append(sent > 0 ? $" ({sent} already sent, by the anonymous-access probe).\n" : ".\n")
            .ToString();
    }
}
