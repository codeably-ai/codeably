using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Chat;

namespace AgentSmith.Server.Services.Sketches;

/// <summary>
/// 2026-12-14-666cb: the Sketches page's two doors over one library. Work it out's: the caller's own conversations (origin
/// person or series) within the projects they hold dialog.write in. The PoC door: the PoC conversations the caller may
/// read (<see cref="PocChatAdmission.MayReadAsync"/>). Each lists one tile per key, without a byte of the pages.
/// </summary>
internal sealed class SketchLibrary(SketchLibraryReadRepository library, SketchShareRepository shares, SketchTiles tiles)
{
    private const string Platform = DispatcherDefaults.PlatformDashboard;

    public async Task<IReadOnlyList<SketchTile>> WorkItOutAsync(string owner, ProjectScope scope, CancellationToken ct) =>
        await TilesAsync(await library.WorkItOutSessionsAsync(Platform, owner, scope, ct), ct);

    /// <summary>The PoC door; the admission comes from the route, since it is registered only while PoCs are on.</summary>
    public async Task<IReadOnlyList<SketchTile>> PocAsync(ClaimsPrincipal user, PocChatAdmission admission, CancellationToken ct)
    {
        List<SpecDialogSession> reached = [];
        ArgumentNullException.ThrowIfNull(admission);
        foreach (var session in await library.PocSessionsAsync(Platform, ct))
            if (await admission.MayReadAsync(user, session, ct)) reached.Add(session);
        return await TilesAsync(reached, ct);
    }

    private async Task<IReadOnlyList<SketchTile>> TilesAsync(IReadOnlyList<SpecDialogSession> sessions, CancellationToken ct)
    {
        if (sessions.Count == 0) return [];
        var ids = sessions.Select(s => s.SessionId).ToList();
        var pages = await library.PagesAsync(ids, ct);
        return tiles.Of(sessions, pages, await shares.ActiveOfAsync(ids, ct));
    }
}
