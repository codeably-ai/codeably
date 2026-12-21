using System.Text.Json;
using AgentSmith.Contracts.Investigation;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>2026-12-20-7534h: the finding in a master's answer — the outermost JSON object it holds, fenced or not; null when
/// there is none or it names no cause.</summary>
public static class InvestigationFindingReader
{
    public static InvestigationFinding? Read(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return null;
        var start = answer.IndexOf('{');
        var end = answer.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try
        {
            var raw = JsonSerializer.Deserialize<InvestigationFinding>(answer[start..(end + 1)], new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (raw is null || string.IsNullOrWhiteSpace(raw.Cause)) return null;
            return raw with
            {
                Confidence = string.IsNullOrWhiteSpace(raw.Confidence) ? "unstated" : raw.Confidence.Trim(),
                Evidence = raw.Evidence ?? [], Files = raw.Files ?? [],
            };
        }
        catch (JsonException) { return null; }
    }
}
