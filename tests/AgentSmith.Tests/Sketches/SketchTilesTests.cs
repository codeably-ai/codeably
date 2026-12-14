using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Sketches;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.Sketches;

/// <summary>2026-12-14-666cb: one tile per (conversation, key) on its newest version, newest first, a closed conversation
/// opened by nothing, the subject falling back to the first line the person wrote.</summary>
public sealed class SketchTilesTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Of_TwoVersionsAndTwoKeys_OneTilePerKeyOnTheNewestVersion_NewestFirst()
    {
        var session = Session("s1", isOpen: false);
        SketchPageRow[] pages =
        [
            new("s1", "mock-a", "start", 1, At, HasShot: false),
            new("s1", "mock-b", "start", 3, At.AddMinutes(5), HasShot: true),
            new("s1", "mock-c", "detail", 2, At.AddMinutes(1), HasShot: true),
            new("gone", "mock-d", "start", 4, At.AddMinutes(9), HasShot: true),
        ];
        SketchShare[] shares = [new() { Token = "t", SessionId = "s1", SetId = "mock-a", CreatedBy = "ann" }];

        var tiles = new SketchTiles().Of([session], pages, shares);

        tiles.Select(t => (t.Key, t.Version)).Should().Equal(("start", 2), ("detail", 1));
        tiles[0].Should().BeEquivalentTo(new { HasShot = true, Shared = true, OpenDialogId = (string?)null, Subject = "a sign-in page" });
        tiles[1].Shared.Should().BeFalse();
    }

    private static SpecDialogSession Session(string id, bool isOpen) => new()
    {
        SessionId = id, Platform = "dashboard", ChannelId = id, ThreadId = id, UserId = "ann", Project = "p",
        Origin = SpecDialogOrigin.Person, IsOpen = isOpen, LastActivityAt = At,
        TranscriptJson = SpecDialogSessionMapper.WriteTranscript([new TranscriptTurn(TranscriptRole.User, "a sign-in page\nmore", At)]),
    };
}
