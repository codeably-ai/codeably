using System.Buffers.Text;
using System.Security.Cryptography;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Sketches;

/// <summary>
/// 2026-12-14-666cb: share links to one sketch version — made, listed and revoked within the conversation the route
/// admitted, and resolved to the page by the anonymous route. A link is an unguessable token of 32 random bytes; it fixes
/// the version's set, so it keeps showing that version. Writes codeably's own table only, as a ratification does: no
/// tracker or repository is touched, so it is no run step.
/// </summary>
public sealed class SketchShares(SketchShareRepository shares, IConversationMockReader mocks, TimeProvider time)
{
    /// <summary>Where a link is served: under /api, the one prefix the dashboard host forwards to the server.</summary>
    public const string SharedPath = "/api/sketches/shared/";

    private const int TokenBytes = 32; // not a limit: the token's entropy, as a personal access token's

    /// <summary>A new link to this version; null when the conversation holds no such version.</summary>
    public async Task<SketchShareView?> ShareAsync(string sessionId, string key, int version, string by, CancellationToken ct)
    {
        var held = (await mocks.ListAsync(sessionId, ct)).FirstOrDefault(m => m.SpecId == key && m.Version == version);
        if (held is null) return null;
        var row = new SketchShare
        {
            Token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes)), SessionId = sessionId, SetId = held.SetId,
            CreatedBy = by,
        };
        await shares.AddAsync(row, ct);
        return View(row, held);
    }

    /// <summary>The unrevoked links to any version of this key, oldest first.</summary>
    public async Task<IReadOnlyList<SketchShareView>> ListAsync(string sessionId, string key, CancellationToken ct)
    {
        var versions = (await mocks.ListAsync(sessionId, ct)).Where(m => m.SpecId == key).ToDictionary(m => m.SetId, StringComparer.Ordinal);
        return [.. (await shares.ActiveOfAsync([sessionId], ct))
            .Where(s => versions.ContainsKey(s.SetId)).Select(s => View(s, versions[s.SetId]))];
    }

    /// <summary>Revokes a link of this conversation; false when it holds none by that id.</summary>
    public Task<bool> RevokeAsync(string sessionId, long shareId, string by, CancellationToken ct) =>
        shares.RevokeAsync(sessionId, shareId, by, time.GetUtcNow(), ct);

    /// <summary>The page an unrevoked token shows; null for an unknown or revoked token, or a version that is gone.</summary>
    public async Task<string?> PageAsync(string token, CancellationToken ct)
    {
        if (await shares.FindActiveByTokenAsync(token, ct) is not { } share) return null;
        var held = (await mocks.ListAsync(share.SessionId, ct)).FirstOrDefault(m => m.SetId == share.SetId);
        return held is null ? null : (await mocks.HtmlAsync(share.SessionId, held.SpecId, held.Version, ct))?.Html;
    }

    private static SketchShareView View(SketchShare row, MockVersion version) =>
        new(row.Id, SharedPath + row.Token, version.SpecId, version.Version, row.CreatedAt, row.CreatedBy);
}
