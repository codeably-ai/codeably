using System.Globalization;
using System.Text.Json;
using AgentSmith.Application.Services.Pocs.SignIn;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the app template's placeholders — {app} the PoC's name, {namespace} its namespace,
/// {host} the target's domain_pattern with the name, {port} the port of the revision the desired state names.
/// 2026-11-30-c7d6: {image} the image by digest (933de's ImageReference), {replicas} the desired replica count and
/// {variables_checksum} the seal's checksum. Replaced as text before the file is parsed, so an unquoted {replicas}
/// reads as an integer; the default template quotes each string. 2026-12-01-6f93: {variables} and {sealed_variables}
/// become sentinels here, which <see cref="PocVariablePlacer"/> turns into the PoC's variables as flow mappings once
/// the file is parsed — only a parsed node tells a whole value from a string fragment. 2026-12-02-ceb4: {app} is the
/// key '&lt;id&gt;-&lt;slug&gt;' and may start with a digit — fit for labels, file names and images, not for a name that must be
/// a DNS-1035 label (a Service, a Helm release a chart names its Service after); those take {namespace} (poc-&lt;key&gt;).
/// 2026-12-07-77d3c: {readiness_path} the desired readiness path, empty for none. 2026-12-21-0b32: the guarded chart's
/// values — {guard_enabled} and {guard_public} (true or false, unquoted), {guard_image}, {poc_id}, {dashboard_url},
/// {data_url} (empty with the guard off), {gateway_peer} (the target's gateway.peer, else its gateway namespace) and
/// {app_secrets}, the sealed variables' names as a flow sequence placed as a whole value like {variables} — never the
/// guard's key.</summary>
public static class PocPlaceholders
{
    public const string Checksum = "{variables_checksum}";

    /// <summary>2026-12-07-77d3c: the PoC's readiness path; empty when it has none, so a chart probes the port over TCP.</summary>
    public const string ReadinessPath = "{readiness_path}";
    public const string Variables = "{variables}";
    public const string SealedVariables = "{sealed_variables}";
    public const string VariablesSentinel = "__codeably_variables__";
    public const string SealedSentinel = "__codeably_sealed_variables__";

    /// <summary>2026-12-21-0b32: the placeholders codeably's guarded app/poc.yaml places; a template without every one
    /// cannot turn the guard on.</summary>
    public const string AppSecrets = "{app_secrets}";
    public static IReadOnlyList<string> Guard { get; } =
        ["{guard_enabled}", "{guard_public}", "{guard_image}", "{poc_id}", "{dashboard_url}", "{data_url}", "{gateway_peer}", AppSecrets];

    public static string Fill(string text, PocRenderInput input)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(input);
        return text.Replace("{app}", input.Name, StringComparison.Ordinal)
            .Replace("{namespace}", input.Namespace, StringComparison.Ordinal)
            .Replace("{host}", input.Host, StringComparison.Ordinal)
            .Replace("{port}", input.Port.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{image}", input.Image, StringComparison.Ordinal)
            .Replace("{replicas}", input.Desired.Replicas.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace(Checksum, input.Seal.VariablesChecksum, StringComparison.Ordinal)
            .Replace(ReadinessPath, input.Desired.ReadinessPath ?? string.Empty, StringComparison.Ordinal)
            .Replace("{guard_enabled}", Bool(input.Guard.Enabled), StringComparison.Ordinal)
            .Replace("{guard_public}", Bool(input.Guard.Public), StringComparison.Ordinal)
            .Replace("{guard_image}", input.Guard.Image, StringComparison.Ordinal)
            .Replace("{poc_id}", input.Guard.PocId > 0 ? input.Guard.PocId.ToString(CultureInfo.InvariantCulture) : string.Empty, StringComparison.Ordinal)
            .Replace("{dashboard_url}", input.Guard.DashboardUrl, StringComparison.Ordinal)
            .Replace("{data_url}", input.Guard.DataUrl, StringComparison.Ordinal)
            .Replace("{gateway_peer}", input.Target.Gateway.PeerNamespace, StringComparison.Ordinal)
            .Replace(AppSecrets, AppSecretNames(input), StringComparison.Ordinal)
            .Replace(SealedVariables, SealedSentinel, StringComparison.Ordinal)
            .Replace(Variables, VariablesSentinel, StringComparison.Ordinal);
    }

    private static string Bool(bool value) => value ? "true" : "false";

    private static string AppSecretNames(PocRenderInput input) =>
        JsonSerializer.Serialize(input.Seal.SecretNames.Where(n => !PocGuardNames.Reserved.Contains(n)).Order(StringComparer.Ordinal).ToArray());
}
