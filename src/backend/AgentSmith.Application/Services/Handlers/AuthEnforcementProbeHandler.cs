using System.Text.RegularExpressions;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Scans.Probes;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-10-0e50c: every read operation (GET, HEAD) the API description secures is called once without credentials,
/// through <see cref="ApiProbe"/> (target only, the run's request bound, recorded as evidence). An operation that
/// answers 2xx answered without credentials; the report goes to the scan master, which triages it like every scanner
/// report. Write operations are never sent: an anonymous write that succeeds has already done its damage.
/// </summary>
public sealed partial class AuthEnforcementProbeHandler(ApiProbe probe, ILogger<AuthEnforcementProbeHandler> logger)
    : ICommandHandler<AuthEnforcementProbeContext>
{
    private const string PathPlaceholder = "1"; // not a limit: the stand-in value for a path parameter

    public async Task<CommandResult> ExecuteAsync(AuthEnforcementProbeContext context, CancellationToken cancellationToken)
    {
        var pipeline = context.Pipeline;
        if (!pipeline.TryGet<string>(ContextKeys.ApiTarget, out var target) || string.IsNullOrWhiteSpace(target))
            return CommandResult.Ok("Skipped — no target (--target)");
        var spec = pipeline.TryGet<SwaggerSpec>(ContextKeys.SwaggerSpecFull, out var full) && full is not null ? full
            : pipeline.TryGet<SwaggerSpec>(ContextKeys.SwaggerSpec, out var compressed) ? compressed : null;
        if (spec is null) return CommandResult.Ok("Skipped — no API description loaded");

        var secured = spec.Endpoints
            .Where(e => e.RequiresAuth && e.Method is "GET" or "HEAD")
            .DistinctBy(e => (e.Method, e.Path))
            .ToList();
        if (secured.Count == 0)
        {
            pipeline.Set(ContextKeys.AuthEnforcement, new AuthEnforcementReport([]));
            return CommandResult.Ok("No read operation the description secures — nothing to probe");
        }

        var entries = new List<AuthEnforcementEntry>();
        string? notProbed = null;
        foreach (var endpoint in secured)
        {
            var path = PathParameter().Replace(endpoint.Path, PathPlaceholder);
            var outcome = await probe.SendAsync(pipeline, new ApiProbeRequest(endpoint.Method, path), cancellationToken);
            if (!outcome.Sent)
            {
                notProbed = $"{secured.Count - entries.Count} operation(s) not probed: {outcome.Refusal}";
                break;
            }
            entries.Add(new AuthEnforcementEntry(endpoint.Method, endpoint.Path, outcome.Result!.Url, outcome.Result.StatusCode));
        }

        var report = new AuthEnforcementReport(entries, notProbed);
        pipeline.Set(ContextKeys.AuthEnforcement, report);
        var summary = $"{entries.Count} secured read operation(s) called without credentials; {report.Answered.Count} answered 2xx"
            + (notProbed is null ? string.Empty : $"; {notProbed}");
        logger.LogInformation("Anonymous-access probe: {Summary}", summary);
        return CommandResult.Ok(summary);
    }

    [GeneratedRegex(@"\{[^}/]+\}")]
    private static partial Regex PathParameter();
}
