using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Providers;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Nuclei;

/// <summary>
/// Runs a Nuclei scan via IToolRunner.
/// Configuration loaded from config/nuclei.yaml.
/// </summary>
public sealed class NucleiSpawner(
    IToolRunner toolRunner,
    NucleiConfig config,
    ToolRunnerConfig toolRunnerConfig,
    ILogger<NucleiSpawner> logger) : INucleiScanner
{
    public async Task<NucleiResult> ScanAsync(
        string targetUrl, string swaggerPath, CancellationToken cancellationToken)
    {
        var dockerHostname = toolRunnerConfig.DockerHostname;
        var dockerTarget = RewriteLocalhostForDocker(targetUrl, dockerHostname);
        var isLocal = dockerTarget.Contains(dockerHostname);

        logger.LogInformation("Starting Nuclei scan: {Target} (container: {DockerTarget})",
            targetUrl, dockerTarget);

        // Build target list from swagger endpoints
        var endpointUrls = NucleiEndpointList.Build(swaggerPath, dockerTarget, out var degradedReason);
        if (degradedReason is not null)
            logger.LogWarning("Nuclei: swagger parse failed for '{Path}' — scanning base URL only (degraded)", swaggerPath);
        logger.LogDebug("Generated {Count} target URLs from swagger spec", endpointUrls.Count);

        var swagger = File.ReadAllText(swaggerPath);
        var extraHosts = isLocal
            ? new Dictionary<string, string> { [dockerHostname] = "host-gateway" }
            : null;

        var endpoints = await RunPassAsync(
            swagger, endpointUrls, config.Tags, extraHosts, degradedReason, cancellationToken);

        if (string.IsNullOrWhiteSpace(config.OriginTags))
            return endpoints;

        // 2026-12-10-0e50a: exposed-file and misconfiguration templates request paths under the URL they
        // are given, so they run once, against the target alone, rather than once per endpoint.
        var origin = await RunPassAsync(
            swagger, [dockerTarget], config.OriginTags, extraHosts, null, cancellationToken);
        return NucleiScanOutcome.Merge(endpoints, origin);
    }

    private async Task<NucleiResult> RunPassAsync(
        string swagger, IReadOnlyList<string> targets, string tags,
        Dictionary<string, string>? extraHosts, string? degradedReason, CancellationToken cancellationToken)
    {
        var inputFiles = new Dictionary<string, string>
        {
            ["swagger.json"] = swagger,
            ["targets.txt"] = string.Join("\n", targets),
        };

        var request = new ToolRunRequest(
            "nuclei", NucleiArgumentBuilder.BuildArguments(config, tags), inputFiles,
            OutputFileName: "results.jsonl",
            ExtraHosts: extraHosts,
            TimeoutSeconds: config.ContainerTimeout);

        var result = await toolRunner.RunAsync(request, cancellationToken);

        var output = result.OutputFileContent ?? result.Stdout;
        var findings = NucleiFindingReader.ParseJsonLines(output);

        if (!string.IsNullOrWhiteSpace(result.Stderr) && result.ExitCode != 0)
            logger.LogWarning("Nuclei stderr: {Stderr}", result.Stderr[..Math.Min(500, result.Stderr.Length)]);

        var scan = NucleiScanOutcome.From(result, findings, degradedReason, config.ContainerTimeout);
        LogOutcome(scan, result, tags);
        return scan;
    }

    /// <summary>
    /// 2026-08-30-26ed: a scan the runner cut off is not a scan that completed, and the
    /// log said "completed" for both — beside the very timeout that had produced the count.
    /// </summary>
    private void LogOutcome(NucleiResult scan, ToolResult result, string tags)
    {
        if (result.CutOff)
            logger.LogWarning("Nuclei scan ({Tags}) {Reason}: {Count} findings from the part it reached",
                tags, scan.DegradedReason, scan.Findings.Count);
        else
            logger.LogInformation("Nuclei scan ({Tags}) completed: {Count} findings in {Duration}s",
                tags, scan.Findings.Count, scan.DurationSeconds);
    }

    internal static string RewriteLocalhostForDocker(string url, string dockerHostname = "host.docker.internal") =>
        url.Replace("://localhost", $"://{dockerHostname}")
           .Replace("://127.0.0.1", $"://{dockerHostname}");

}
