using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: a PoC with its viewers, its technical connections' frames and its audience, read once.</summary>
internal sealed record PocAudienceSnapshot(
    Poc Poc, IReadOnlyList<PocViewer> Viewers, IReadOnlyList<PocConnectionFrame> Frames, PocAudience Audience);
