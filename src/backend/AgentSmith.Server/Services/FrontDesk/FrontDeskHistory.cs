using System.Text.Json;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: a thread's front-desk exchange as it is stored — JSON lines, oldest first, kept to the newest
/// lines that fit dialogue.front_desk_history_chars. A stored text that does not parse reads as no exchange.
/// </summary>
internal static class FrontDeskHistory
{
    public static IReadOnlyList<FrontDeskLine> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<FrontDeskLine>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>The newest lines whose texts together fit <paramref name="maxChars"/>, oldest first.</summary>
    public static string Write(IEnumerable<FrontDeskLine> lines, int maxChars)
    {
        var kept = new List<FrontDeskLine>();
        var used = 0;
        foreach (var line in lines.Reverse())
        {
            used += line.Text.Length;
            if (used > maxChars) break;
            kept.Insert(0, line);
        }
        return JsonSerializer.Serialize(kept);
    }
}
