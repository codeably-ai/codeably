using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Runs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Scans.Probes;

/// <summary>
/// 2026-12-10-0e50c: the one way an api-security-scan sends a request of its own — the anonymous-access probe and the
/// master's api_request both go through it, so its rules hold for both:
/// <list type="bullet">
/// <item>the request takes a path, joined to the scope of the target the operator named (<see cref="ScanScope"/>); a
/// URL is refused, and the joined URL must still be on the target's origin, so nothing leaves the target;</item>
/// <item>read methods are always sent, a write method only when the operator allowed writes (--allow-writes);</item>
/// <item>api_scan.max_probe_requests bounds the run's requests, because each is load on the operator's system;</item>
/// <item>every exchange is recorded under ContextKeys.HttpProbeResults with the persona secrets replaced by the run's
/// masker, so no token reaches the master, the trace or a report;</item>
/// <item>every request sent or refused is one line in the run log, with the URL it reached.</item>
/// </list>
/// </summary>
public sealed class ApiProbe(HttpProbeRunner runner, SecretMasker masker, RunMaskFrame frame, ILogger<ApiProbe> logger)
{
    private static readonly HashSet<string> ReadMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS" };
    private static readonly HashSet<string> RefusedHeaders = new(StringComparer.OrdinalIgnoreCase) { "Host", "Authorization" };
    private const string Anonymous = "anonymous";

    public async Task<ApiProbeOutcome> SendAsync(PipelineContext pipeline, ApiProbeRequest request, CancellationToken ct)
    {
        var outcome = await SendOrRefuseAsync(pipeline, request, ct);
        if (outcome.Result is { } r) logger.LogInformation("api_probe: {Method} {Url} as {Persona} -> HTTP {Status}", r.Method, r.Url, r.Persona, r.StatusCode);
        else logger.LogInformation("api_probe refused: {Method} {Path}: {Refusal}", request.Method, request.Path, outcome.Refusal);
        return outcome;
    }

    private async Task<ApiProbeOutcome> SendOrRefuseAsync(PipelineContext pipeline, ApiProbeRequest request, CancellationToken ct)
    {
        var config = pipeline.TryGet<ApiScanConfig>(ContextKeys.ApiScanConfig, out var c) && c is not null ? c : new ApiScanConfig();
        if (Refusal(pipeline, request, config) is { } refusal) return ApiProbeOutcome.Refused(refusal);

        var scope = ScanScope.Of(pipeline.Get<string>(ContextKeys.ApiTarget));
        var url = scope.Join(request.Path.Trim());
        if (!string.IsNullOrWhiteSpace(request.Query)) url += "?" + request.Query.TrimStart('?');
        if (!scope.Contains(url))
            return ApiProbeOutcome.Refused($"'{request.Path}' does not stay on the target {scope.Origin}; give a path under it");

        var persona = string.IsNullOrWhiteSpace(request.Persona) ? Anonymous : request.Persona.Trim();
        var token = persona == Anonymous ? null : Sessions(pipeline)[persona];
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(config.ProbeTimeoutSeconds));
        var sent = await runner.ProbeAsync(persona, request.Method, url, token, request.Body, null, timeout.Token, request.Headers);
        var recorded = Masked(pipeline, sent, config.ProbeBodyChars);
        Record(pipeline, recorded);
        return new ApiProbeOutcome(recorded, null);
    }

    private static string? Refusal(PipelineContext pipeline, ApiProbeRequest request, ApiScanConfig config)
    {
        if (!pipeline.TryGet<string>(ContextKeys.ApiTarget, out var target) || string.IsNullOrWhiteSpace(target))
            return "this run names no target (--target), so there is nothing a probe may reach";
        var path = request.Path?.Trim() ?? string.Empty;
        if (path.Contains("://", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
            return $"'{path}' is a URL; api_request takes a path under the target, such as /api/orders/1";
        if (!ReadMethods.Contains(request.Method) && !AllowsWrites(pipeline))
            return $"{request.Method.ToUpperInvariant()} is a write method and this scan is read-only; the operator allows writes with --allow-writes, for a test system only";
        if (request.Headers?.Keys.FirstOrDefault(RefusedHeaders.Contains) is { } header)
            return $"the {header} header is set by the probe itself (persona and target), not by the caller";
        var persona = request.Persona?.Trim();
        if (!string.IsNullOrEmpty(persona) && persona != Anonymous && !Sessions(pipeline).ContainsKey(persona))
            return $"no signed-in persona '{persona}'; known: {string.Join(", ", [Anonymous, .. Sessions(pipeline).Keys])}";
        var sentSoFar = Recorded(pipeline).Count;
        return sentSoFar >= config.MaxProbeRequests
            ? $"this run has sent {sentSoFar} probe requests, the bound api_scan.max_probe_requests ({config.MaxProbeRequests}) "
              + "that keeps a scan's load on the operator's system in check; raise it in codeably.yml to send more"
            : null;
    }

    private static bool AllowsWrites(PipelineContext pipeline) =>
        pipeline.TryGet<bool>(ContextKeys.ApiProbeAllowWrites, out var allow) && allow;

    internal static IReadOnlyDictionary<string, string> Sessions(PipelineContext pipeline) =>
        pipeline.TryGet<Dictionary<string, string>>(ContextKeys.PersonaSessions, out var sessions) && sessions is not null
            ? sessions : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>2026-12-10-5c2e: the requests this run has sent so far, the count the request bound is checked against.</summary>
    public static int SentCount(PipelineContext pipeline)
    {
        if (!pipeline.TryGet<List<HttpProbeResult>>(ContextKeys.HttpProbeResults, out var list) || list is null) return 0;
        lock (list) return list.Count;
    }

    private static List<HttpProbeResult> Recorded(PipelineContext pipeline)
    {
        if (pipeline.TryGet<List<HttpProbeResult>>(ContextKeys.HttpProbeResults, out var list) && list is not null) return list;
        list = [];
        pipeline.Set(ContextKeys.HttpProbeResults, list);
        return list;
    }

    private static void Record(PipelineContext pipeline, HttpProbeResult result)
    {
        var list = Recorded(pipeline);
        lock (list) list.Add(result);
    }

    // The persona secrets join the run's frame for these replacements only; the one SecretMasker does the masking.
    private HttpProbeResult Masked(PipelineContext pipeline, HttpProbeResult result, int bodyChars)
    {
        var secrets = Sessions(pipeline).Values.Concat(Passwords(pipeline)).Where(v => !string.IsNullOrEmpty(v));
        using var _ = frame.Begin(frame.Current.Concat(secrets), frame.Project);
        var body = masker.Apply(result.ResponseBody);
        var headers = result.ResponseHeaders.ToDictionary(h => h.Key, h => masker.Apply(h.Value), StringComparer.OrdinalIgnoreCase);
        var kept = body.Length > bodyChars ? body[..bodyChars] + $"\n[… {body.Length - bodyChars} more characters]" : body;
        return result with { ResponseBody = kept, ResponseHeaders = headers };
    }

    private static IEnumerable<string> Passwords(PipelineContext pipeline) =>
        pipeline.TryGet<Dictionary<string, PersonaCredentials>>(ContextKeys.Personas, out var credentials) && credentials is not null
            ? credentials.Values.Select(c => c.Password) : [];
}
