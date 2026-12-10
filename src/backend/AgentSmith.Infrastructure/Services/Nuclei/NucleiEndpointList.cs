using System.Text.Json;

namespace AgentSmith.Infrastructure.Services.Nuclei;

/// <summary>
/// The endpoint pass's target list: the target and one URL per path of the description. Every line
/// is built from the target, so the list cannot leave it (2026-12-10-0e50a moved it out of the spawner).
/// </summary>
internal static class NucleiEndpointList
{
    internal static List<string> Build(
        string swaggerPath, string baseUrl, out string? degradedReason)
    {
        var urls = new List<string> { baseUrl };
        degradedReason = null;

        try
        {
            var json = File.ReadAllText(swaggerPath);
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("paths", out var paths))
            {
                var trimmedBase = baseUrl.TrimEnd('/');
                foreach (var path in paths.EnumerateObject())
                {
                    var endpointPath = path.Name
                        .Replace("{id}", "1")
                        .Replace("{Id}", "1");

                    urls.Add($"{trimmedBase}{endpointPath}");
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            degradedReason = "swagger parse failed; scanned base URL only";
        }

        return urls.Distinct().ToList();
    }
}
