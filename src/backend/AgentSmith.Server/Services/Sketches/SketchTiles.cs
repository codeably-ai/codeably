using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Sketches;

/// <summary>
/// 2026-12-14-666cb: the tiles of some conversations — one per (conversation, key), on its newest version, with the tags
/// its transcript (ratifications) and its unrevoked links give it, its author the conversation's owner; newest first.
/// </summary>
public sealed class SketchTiles
{
    public IReadOnlyList<SketchTile> Of(
        IReadOnlyList<SpecDialogSession> sessions, IReadOnlyList<SketchPageRow> pages, IReadOnlyList<SketchShare> shares)
    {
        var shared = shares.Select(s => (s.SessionId, s.SetId)).ToHashSet();
        var bySession = sessions.ToDictionary(s => s.SessionId, StringComparer.Ordinal);
        return [.. pages.Where(p => bySession.ContainsKey(p.SessionId))
            .GroupBy(p => (p.SessionId, p.Key))
            .Select(key => Tile(bySession[key.Key.SessionId], [.. key.OrderBy(p => p.Id)], shared))
            .OrderByDescending(t => t.At)];
    }

    private static SketchTile Tile(
        SpecDialogSession session, IReadOnlyList<SketchPageRow> versions, HashSet<(string, string)> shared)
    {
        var newest = versions[^1];
        var transcript = SpecDialogSessionMapper.ReadTranscript(session.TranscriptJson);
        var ratified = RatifiedMocks.Of(transcript).ContainsKey(newest.Key);
        var isPoc = session.Origin == SpecDialogOrigin.Poc;
        return new SketchTile(
            isPoc ? SketchTile.Poc : SketchTile.WorkItOut, session.SessionId, newest.Key, versions.Count, newest.HasShot, newest.At,
            Subject(session, transcript), session.UserId, session.IsOpen ? session.ThreadId : null, session.PocId,
            Ratified: ratified, Shared: versions.Any(v => shared.Contains((session.SessionId, v.SetId))),
            BuiltAsPoc: isPoc && ratified && session.PocId is not null);
    }

    /// <summary>What the conversation is about: its subject, else the first line the person wrote.</summary>
    private static string Subject(SpecDialogSession session, IReadOnlyList<TranscriptTurn> transcript) =>
        session.Subject
            ?? transcript.FirstOrDefault(t => t.Role == TranscriptRole.User && t.Kind is null)?.Text.Split('\n')[0] ?? string.Empty;
}
