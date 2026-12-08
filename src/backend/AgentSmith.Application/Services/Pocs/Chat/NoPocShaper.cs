using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a composition without the server's PoC store shapes no PoC.</summary>
public sealed class NoPocShaper : IPocShaper
{
    public Task<PocShapeAnswer> ShapeAsync(PocShapeOrder order, CancellationToken ct) =>
        Task.FromResult(PocShapeAnswer.Refused("This installation keeps no PoCs, so none can be shaped."));
}
