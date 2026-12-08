namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3e: the names of a PoC's preview app — its own namespace &lt;poc namespace&gt;-preview (so the template's
/// fixed names never meet the PoC's), the Application poc-&lt;key&gt;-preview its file holds, the subdomain
/// &lt;address&gt;-preview and the file &lt;key&gt;-preview.yaml beside the PoC's. A new address may not end in the suffix.
/// </summary>
public static class PocPreviewNames
{
    public const string Suffix = "-preview";

    /// <summary>The longest Kubernetes namespace, a DNS label (RFC 1123).</summary>
    public const int MaxNamespaceChars = 63; // not a limit: Kubernetes' bound on a namespace name

    public static string Namespace(string key) => PocNamespace.For(key) + Suffix;

    public static string Application(string key) => PocNamespace.For(key) + Suffix;

    public static string Address(string address) => address + Suffix;

    /// <summary>The name the preview's file is written under, &lt;deploy_root&gt;/&lt;this&gt;.yaml.</summary>
    public static string File(string key) => key + Suffix;

    public static bool EndsWithSuffix(string? address) =>
        address is not null && address.EndsWith(Suffix, StringComparison.Ordinal);
}
