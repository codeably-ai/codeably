using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: the build sandbox of a PoC conversation — taken back from its hold or created, and kept for
/// the next turn when this one ends.</summary>
public interface IPocBuildSandboxes
{
    /// <summary>The conversation's sandbox on the dev image of <paramref name="templateVersion"/>; a version dev-images.json
    /// records no image for is refused with the sentence why.</summary>
    Task<(PocBuildSandbox? Sandbox, string? Refusal)> GetOrCreateAsync(
        string conversationId, string templateVersion, ResolvedProject project, CancellationToken ct);

    /// <summary>Holds the sandbox for the conversation's next turn; one its backend cannot hold is removed.</summary>
    ValueTask KeepAsync(PocBuildSandbox sandbox);
}
