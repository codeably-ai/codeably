using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a composition without the server's preview gate wakes no preview.</summary>
public sealed class NoPocPreviewWakes : IPocPreviewWakes
{
    public Task<string> WakeAsync(long pocId, string actor, CancellationToken ct) =>
        Task.FromResult("This installation runs no previews.");
}
