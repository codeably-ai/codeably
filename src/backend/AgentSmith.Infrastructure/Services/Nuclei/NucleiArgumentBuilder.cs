using AgentSmith.Contracts.Models;

namespace AgentSmith.Infrastructure.Services.Nuclei;

/// <summary>
/// Builds the Nuclei command line from its configuration, the way
/// <see cref="Zap.ZapArgumentBuilder"/> does for ZAP. The target list and the results
/// file are named against {work}, which the tool runner resolves.
/// </summary>
internal static class NucleiArgumentBuilder
{
    /// <summary>The endpoint pass, over the configured tags.</summary>
    internal static List<string> BuildArguments(NucleiConfig config) => BuildArguments(config, config.Tags);

    /// <summary>One pass over <paramref name="tags"/>. 2026-12-10-0e50a: redirects are followed on the same
    /// host only — a redirect to another host is a host the operator did not name.</summary>
    internal static List<string> BuildArguments(NucleiConfig config, string tags) =>
    [
        "-list", "{work}/targets.txt",
        "-jsonl",
        "-output", "{work}/results.jsonl",
        "-severity", config.Severity,
        "-tags", tags,
        "-exclude-tags", config.ExcludeTags,
        "-follow-host-redirects",
        "-no-interactsh",
        "-timeout", config.Timeout.ToString(),
        "-retries", config.Retries.ToString(),
        "-no-mhe",
        "-concurrency", config.Concurrency.ToString(),
        "-rate-limit", config.RateLimit.ToString(),
    ];
}
