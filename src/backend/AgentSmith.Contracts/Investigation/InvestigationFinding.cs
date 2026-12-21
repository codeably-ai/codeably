using System.Text;
using System.Text.Json.Serialization;

namespace AgentSmith.Contracts.Investigation;

/// <summary>2026-12-20-7534h: what an investigation found — the cause, how sure the master is, the evidence that shows it
/// (each a connection, the query sent and what it showed) and the files the cause lives in.</summary>
public sealed record InvestigationFinding(
    [property: JsonPropertyName("cause")] string Cause,
    [property: JsonPropertyName("confidence")] string Confidence,
    [property: JsonPropertyName("evidence")] IReadOnlyList<FindingEvidence> Evidence,
    [property: JsonPropertyName("files")] IReadOnlyList<string> Files)
{
    /// <summary>The finding as the conversation reads it.</summary>
    public string Render(string runId)
    {
        var text = new StringBuilder($"Investigation {runId} found (confidence {Confidence}):\n\n{Cause}\n");
        if (Evidence.Count > 0) text.Append("\nEvidence:\n");
        foreach (var e in Evidence) text.Append($"- {e.Connection}: `{e.Query}` showed {e.Showed}\n");
        if (Files.Count > 0) text.Append($"\nFiles: {string.Join(", ", Files)}\n");
        return text.ToString().TrimEnd();
    }
}

/// <summary>2026-12-20-7534h: one piece of an investigation's evidence.</summary>
public sealed record FindingEvidence(
    [property: JsonPropertyName("connection")] string Connection,
    [property: JsonPropertyName("query")] string Query,
    [property: JsonPropertyName("showed")] string Showed);
