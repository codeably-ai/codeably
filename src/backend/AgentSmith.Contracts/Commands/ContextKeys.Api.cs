namespace AgentSmith.Contracts.Commands;

/// <summary>
/// API-security PipelineContext keys: Swagger spec + scanner outputs (Nuclei,
/// Spectral, ZAP), the API-scan target descriptor, aggregated finding summaries,
/// HTTP probe results, and output-format/dir selectors used by IOutputStrategy.
/// </summary>
public static partial class ContextKeys
{
    public const string OutputFormat = "OutputFormat";
    public const string OutputDir = "OutputDir";

    public const string SwaggerSpec = "SwaggerSpec";
    public const string SwaggerPath = "SwaggerPath";

    public const string NucleiResult = "NucleiResult";
    public const string ZapResult = "ZapResult";
    public const string SpectralResult = "SpectralResult";
    public const string ZapFailed = "ZapFailed";

    public const string ApiTarget = "ApiTarget";
    public const string ApiScanFindingsSummary = "ApiScanFindingsSummary";
    public const string ApiScanFindingsByCategory = "ApiScanFindingsByCategory";
    public const string ScannerTopFindings = "ScannerTopFindings";

    /// <summary>2026-12-10-0e50c: every request the scan sent of its own (anonymous-access probe, api_request), in
    /// order, as List&lt;HttpProbeResult&gt; — the evidence a finding on a probed endpoint stands on.</summary>
    public const string HttpProbeResults = "HttpProbeResults";

    /// <summary>2026-12-10-0e50c: the run's ApiScanConfig (codeably.yml api_scan:).</summary>
    public const string ApiScanConfig = "ApiScanConfig";

    /// <summary>2026-12-10-0e50c: personas the operator handed a token for (--persona-token), name → token; they need no
    /// sign-in. Separate from ContextKeys.Personas, which holds credentials.</summary>
    public const string PersonaTokens = "PersonaTokens";

    /// <summary>2026-12-10-0e50c: the signed-in personas a probe can act as, name → bearer token (SessionSetup).</summary>
    public const string PersonaSessions = "PersonaSessions";

    /// <summary>2026-12-10-0e50c: true when the operator allowed write methods against the target (--allow-writes).</summary>
    public const string ApiProbeAllowWrites = "ApiProbeAllowWrites";

    /// <summary>2026-12-10-0e50c: the AuthEnforcementReport — which secured read operations answered without credentials.</summary>
    public const string AuthEnforcement = "AuthEnforcement";

    /// <summary>2026-08-30-c6ec: the SurfaceDifferenceReport — what the served interface
    /// offers that no declared first-party client was found to exercise, bounded by the
    /// account of what the reading of the client sources covered. Always set by the step:
    /// a run missing an input records WHY it was not computed, because an empty difference
    /// and an uncomputed one read the same and only one of them is a clean bill.</summary>
    public const string SurfaceDifference = "SurfaceDifference";
}
