using System.Text;
using System.Text.Json.Serialization;
using AgentSmith.Contracts.Investigation;

namespace AgentSmith.Contracts.Deployment;

/// <summary>2026-12-20-7534i: what a deploy watch found — the error signatures it compared before and after the deploy, each
/// tied to the spec it attributes it to (or none), and what limited the attribution.</summary>
public sealed record DeployWatchFinding(
    [property: JsonPropertyName("signatures")] IReadOnlyList<DeployWatchSignature> Signatures,
    [property: JsonPropertyName("note")] string? Note = null)
{
    public const string High = "high";
    public const string Medium = "medium";

    /// <summary>The new signatures a fix is proposed for: attributed to a spec with confidence high or medium.</summary>
    public IEnumerable<DeployWatchSignature> Proposable => Signatures.Where(s => s.New && !string.IsNullOrWhiteSpace(s.Spec)
        && (string.Equals(s.Confidence, High, StringComparison.OrdinalIgnoreCase) || string.Equals(s.Confidence, Medium, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The finding as the run page reads it.</summary>
    public string Render(string runId)
    {
        var fresh = Signatures.Where(s => s.New).ToList();
        var text = new StringBuilder($"Deploy watch {runId}: {fresh.Count} new error signature(s) of {Signatures.Count}.\n");
        foreach (var s in fresh)
        {
            text.Append($"\n- {s.Signature} (confidence {s.Confidence}{(s.Spec is { Length: > 0 } spec ? $", spec {spec}" : ", no spec")})\n");
            foreach (var e in s.Evidence) text.Append($"  - {e.Connection}: `{e.Query}` showed {e.Showed}\n");
        }
        if (!string.IsNullOrWhiteSpace(Note)) text.Append($"\n{Note}\n");
        return text.ToString().TrimEnd();
    }
}

/// <summary>2026-12-20-7534i: one error signature: whether it is new after the deploy, the spec it is tied to, how sure the
/// tie is, the evidence and the frames' files.</summary>
public sealed record DeployWatchSignature(
    [property: JsonPropertyName("signature")] string Signature,
    [property: JsonPropertyName("new")] bool New,
    [property: JsonPropertyName("spec")] string? Spec,
    [property: JsonPropertyName("confidence")] string Confidence,
    [property: JsonPropertyName("evidence")] IReadOnlyList<FindingEvidence> Evidence,
    [property: JsonPropertyName("files")] IReadOnlyList<string> Files);
