namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-10-0e50c: the bounds on the requests an api-security-scan sends of its own — the anonymous-access probe
/// and the master's api_request calls — from codeably.yml's top-level <c>api_scan:</c> block. Each bound is load on the
/// operator's own system, so it is the operator's to set.
/// </summary>
public sealed class ApiScanConfig
{
    /// <summary>The most requests one scan run sends through api_request and the anonymous-access probe together.</summary>
    public int MaxProbeRequests { get; set; } = 200;

    /// <summary>The characters of a response body a probe keeps for the master and the evidence.</summary>
    public int ProbeBodyChars { get; set; } = 4000;

    /// <summary>The seconds one probe request may take before it is recorded as failed.</summary>
    public int ProbeTimeoutSeconds { get; set; } = 30;

    /// <summary>What is wrong with these values, one sentence each; empty when nothing is.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (MaxProbeRequests < 0)
            problems.Add($"api_scan.max_probe_requests is {MaxProbeRequests}; it must be zero (no probe requests) or more, "
                + "because it bounds the requests a scan sends to the operator's own system");
        if (ProbeBodyChars <= 0)
            problems.Add($"api_scan.probe_body_chars is {ProbeBodyChars}; it must be positive, because a probe that keeps "
                + "no body leaves the master and the evidence nothing to read");
        if (ProbeTimeoutSeconds <= 0)
            problems.Add($"api_scan.probe_timeout_seconds is {ProbeTimeoutSeconds}; it must be positive, because a request "
                + "with no time to answer is never sent");
        return problems;
    }
}
