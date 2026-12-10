using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Infrastructure.Services.Zap;

/// <summary>
/// Builds command-line arguments for ZAP scan types.
/// </summary>
internal static class ZapArgumentBuilder
{
    internal static List<string> BuildArguments(
        string scanType, string dockerTarget, string? swaggerPath,
        Dictionary<string, string> inputFiles)
    {
        return scanType.ToLowerInvariant() switch
        {
            "full-scan" => BuildFullScanArgs(dockerTarget),
            "api-scan" => BuildApiScanArgs(dockerTarget, swaggerPath, inputFiles),
            _ => BuildBaselineArgs(dockerTarget),
        };
    }

    private static List<string> BuildBaselineArgs(string target)
    {
        return ["zap-baseline.py", "-t", target, "-J", "{work}/zap-report.json", "-l", "WARN"];
    }

    private static List<string> BuildFullScanArgs(string target)
    {
        return ["zap-full-scan.py", "-t", target, "-J", "{work}/zap-report.json", "-l", "WARN"];
    }

    private static List<string> BuildApiScanArgs(
        string target, string? swaggerPath, Dictionary<string, string> inputFiles)
    {
        if (!string.IsNullOrWhiteSpace(swaggerPath) && File.Exists(swaggerPath))
        {
            var specContent = InjectServerUrl(File.ReadAllText(swaggerPath), target);
            inputFiles["swagger.json"] = specContent;
            return ["zap-api-scan.py", "-t", "{work}/swagger.json", "-f", "openapi", "-J", "{work}/zap-report.json", "-l", "WARN"];
        }

        // Fallback: use target URL directly for api-scan
        return ["zap-api-scan.py", "-t", target, "-f", "openapi", "-J", "{work}/zap-report.json", "-l", "WARN"];
    }

    /// <summary>
    /// Puts every server the description names on the target (2026-12-10-0e50a): ZAP scans the
    /// servers a description names, so a description written for another host would send the scan
    /// there. OpenAPI 3: an absolute server keeps its path on the target's origin, a relative one is
    /// joined to the target, and none at all means the target — ZAP fails with "Unable to obtain any
    /// server URL" without one. Swagger 2.0: host and schemes become the target's, and basePath the
    /// target's path joined with the description's. A description that is not JSON is passed through.
    /// </summary>
    internal static string InjectServerUrl(string specJson, string targetUrl)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(specJson);
        }
        catch (JsonException)
        {
            return specJson;
        }

        if (root is not JsonObject document
            || !Uri.TryCreate(targetUrl, UriKind.Absolute, out var target)
            || (target.Scheme != Uri.UriSchemeHttp && target.Scheme != Uri.UriSchemeHttps)) return specJson;
        var scope = ScanScope.Of(targetUrl);

        if (document.ContainsKey("swagger"))
            OnTarget2(document, scope);
        else
            document["servers"] = OnTarget3(document["servers"] as JsonArray, scope);

        return document.ToJsonString();
    }

    private static JsonArray OnTarget3(JsonArray? servers, ScanScope scope)
    {
        var urls = (servers ?? [])
            .Select(server => Text((server as JsonObject)?["url"]))
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => scope.Join(ServerPath(url!)))
            .DefaultIfEmpty(scope.Join(string.Empty))
            .Distinct(StringComparer.Ordinal);

        return [.. urls.Select(url => (JsonNode)new JsonObject { ["url"] = url })];
    }

    /// <summary>The path of a server URL: an absolute one's (a templated host such as
    /// "{scheme}://{host}/api" included), a relative one as written.</summary>
    private static string ServerPath(string url)
    {
        var hostStart = url.IndexOf("://", StringComparison.Ordinal);
        if (hostStart < 0) return url;
        var pathStart = url.IndexOf('/', hostStart + 3);
        return pathStart < 0 ? string.Empty : url[pathStart..];
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static void OnTarget2(JsonObject document, ScanScope scope)
    {
        var basePath = Text(document["basePath"]) ?? string.Empty;
        document["host"] = scope.Authority;
        document["schemes"] = new JsonArray(scope.Scheme);
        document["basePath"] = new Uri(scope.Join(basePath)).AbsolutePath;
    }
}
