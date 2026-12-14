using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Pocs;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Sketches;

/// <summary>2026-12-14-666cb: conversations holding a sketch, for the Sketches page and share link tests — a Work it out one
/// owned by a principal, or a PoC one of ann's PoC (bob as co-maker on request), optionally with a ratified version.</summary>
internal sealed class SketchSeed(PocImportFixture fixture)
{
    public const string Page = "<!doctype html><h1>Shared sketch</h1>";
    public const string Key = "start-page";

    public async Task<string> WorkItOutAsync(string name, string owner, bool ratified = false)
    {
        await SessionAsync(name, owner, SpecDialogOrigin.Person, null, ratified);
        await SketchAsync($"s-{name}");
        return $"s-{name}";
    }

    public async Task<string> PocAsync(string name, bool withCoMaker = false, bool ratified = false)
    {
        Poc? poc = null;
        await fixture.SeedAsync(async db =>
        {
            poc = await PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann"));
            if (withCoMaker) db.Add(new PocMaker { PocId = poc.Id, Principal = "bob-person", Name = "Bob" });
            await db.SaveChangesAsync();
        });
        await SessionAsync(name, "ann-person", SpecDialogOrigin.Poc, poc!.Id, ratified);
        await SketchAsync($"s-{name}");
        return $"s-{name}";
    }

    private async Task SketchAsync(string sessionId)
    {
        var mocks = fixture.Server.Services.GetRequiredService<IConversationMocks>();
        var (version, _) = await mocks.AddAsync(sessionId, Key, Page, CancellationToken.None);
        await mocks.SetShotAsync(sessionId, version!.SetId, [0xFF, 0xD8, 0xFF], CancellationToken.None);
    }

    private Task SessionAsync(string name, string owner, string origin, long? pocId, bool ratified) => fixture.SeedAsync(async db =>
    {
        var at = DateTimeOffset.UtcNow;
        List<TranscriptTurn> transcript = [new(TranscriptRole.User, $"{name} sign-in page", at)];
        if (ratified)
            transcript.Add(new(TranscriptRole.User, "Ratified.", at, SpecDialogTurnKind.MockRatified, Mock: new MockRatificationTurn(Key, 1, owner)));
        db.Add(new SpecDialogSession
        {
            SessionId = $"s-{name}", Platform = "dashboard", ChannelId = name, ThreadId = name, UserId = owner,
            Project = "poc-ann", Origin = origin, PocId = pocId, IsOpen = true, LastActivityAt = at,
            TranscriptJson = SpecDialogSessionMapper.WriteTranscript(transcript),
        });
        await db.SaveChangesAsync();
    });
}
