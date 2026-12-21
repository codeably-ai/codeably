using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AgentSmith.Application.Services.SpecDialog;
using AgentSmith.Contracts.Deployment;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.Deployment;

/// <summary>2026-12-20-7534i: the fix spec a deploy watch proposes for one shipped spec — a new id (a later spec mints its own
/// number and says what it follows), requiring the spec, its facts the watch's evidence.</summary>
public static class DeployWatchFixDraft
{
    private static readonly JsonSerializerOptions Quoted = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static SpecOutcome Build(string fixId, string specId, string ticketId, string version, string environment,
        IReadOnlyList<DeployWatchSignature> signatures)
    {
        ArgumentNullException.ThrowIfNull(signatures);
        var yaml = new StringBuilder($"spec: {fixId}\n")
            .Append($"goal: {Q($"Fix the new error that deploy {version} to {environment} shows since spec {specId} shipped.")}\n")
            .Append($"requires: [{specId}]\nfacts:\n")
            .Append($"  - claim: {Q($"Spec {specId} shipped through ticket {ticketId} in deploy {version} to {environment}.")}\n")
            .Append("    evidence: \"the deploy watch's change map\"\n");
        foreach (var s in signatures)
            yaml.Append($"  - claim: {Q($"'{s.Signature}' appears after T0 and not before (confidence {s.Confidence}).")}\n")
                .Append($"    evidence: {Q(string.Join("; ", s.Evidence.Select(e => $"{e.Connection}: {e.Query} showed {e.Showed}")))}\n");
        var files = signatures.SelectMany(s => s.Files).Distinct(StringComparer.Ordinal).ToList();
        yaml.Append("steps:\n")
            .Append($"  - id: fix\n    action: {Q($"Find why the error is raised{(files.Count > 0 ? $" in {string.Join(", ", files)}" : string.Empty)} and fix it.")}\n")
            .Append("  - id: test\n    action: \"Add a test that reproduces the error and passes with the fix.\"\n")
            .Append($"done:\n  - {Q($"The error no longer appears after the next deploy to {environment}.")}\n");
        return new SpecOutcome(new SpecDraftReader().Read(yaml.ToString()));
    }

    private static string Q(string text) => JsonSerializer.Serialize(text, Quoted);
}
