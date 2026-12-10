using System.ComponentModel;
using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Scans.Probes;
using AgentSmith.Contracts.Commands;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-10-0e50c: api_request — the api-security master sends a request to the target it scans, as a signed-in
/// persona or anonymously, to prove or drop what it suspects from the code and the scanner reports. Every rule (path
/// under the target, read-only unless writes are allowed, the run's request bound, masking, recording) is
/// <see cref="ApiProbe"/>'s, so the tool cannot reach further than the anonymous-access probe does.
/// </summary>
public sealed class ApiProbeToolHost(ApiProbe probe, PipelineContext pipeline) : IToolHost
{
    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? step, string? investigatorMode) =>
        [AIFunctionFactory.Create(ApiRequest, name: "api_request")];

    [Description("Sends one HTTP request to the API under test and returns status, headers and body. Takes a PATH under "
        + "the scan's target (e.g. /api/orders/42), never a URL; it cannot reach any other host. Read methods (GET, HEAD, "
        + "OPTIONS) are always allowed; write methods only when the operator started the scan with --allow-writes. Act as a "
        + "signed-in persona to test object- and function-level authorization, or anonymously to test authentication. "
        + "Each request is recorded as evidence and counts against the run's request bound.")]
    public async Task<string> ApiRequest(
        [Description("HTTP method, e.g. GET.")] string method,
        [Description("Path under the target, starting with '/'. Fill path parameters with real values.")] string path,
        [Description("Persona to act as (one of the signed-in personas), or 'anonymous' / empty for no credentials.")] string? persona = null,
        [Description("Query string without the leading '?', e.g. page=1&size=500.")] string? query = null,
        [Description("JSON request body, for write methods.")] string? body = null,
        [Description("Extra request headers as name→value; Authorization and Host are set by the probe.")] Dictionary<string, string>? headers = null,
        CancellationToken ct = default)
    {
        var outcome = await probe.SendAsync(pipeline, new ApiProbeRequest(method, path, persona, query, body, headers), ct);
        if (!outcome.Sent) return "Refused: " + outcome.Refusal;

        var result = outcome.Result!;
        var text = new StringBuilder($"{result.Method} {result.Url} as {result.Persona} → HTTP {result.StatusCode} ({result.DurationMs} ms)\n");
        foreach (var (name, value) in result.ResponseHeaders) text.Append(name).Append(": ").Append(value).Append('\n');
        return text.Append('\n').Append(result.ResponseBody).ToString();
    }

    /// <summary>True when this run scans a live target, the only run api_request belongs to.</summary>
    public static bool Applies(PipelineContext pipeline) =>
        pipeline.TryGet<string>(ContextKeys.ApiTarget, out var target) && !string.IsNullOrWhiteSpace(target);
}
