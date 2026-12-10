namespace AgentSmith.Contracts.Models;

/// <summary>
/// Configuration for the Nuclei scanner, loaded from config/nuclei.yaml.
/// </summary>
public sealed class NucleiConfig
{
    public string Tags { get; set; } = "api,auth,token,cors,ssl";

    /// <summary>2026-12-10-0e50a: the tags of a second pass against the target's origin alone — exposed files,
    /// misconfiguration and configuration templates request paths under the URL they are given, so they run
    /// once against the origin, not once per endpoint. Empty = no second pass.</summary>
    public string OriginTags { get; set; } = "exposure,misconfig,config";
    public string ExcludeTags { get; set; } = "dos,fuzz";
    public string Severity { get; set; } = "critical,high,medium,low";
    public int Timeout { get; set; } = 10;
    public int Retries { get; set; } = 1;
    public int Concurrency { get; set; } = 10;
    public int RateLimit { get; set; } = 50;
    public int ContainerTimeout { get; set; } = 180;
}
