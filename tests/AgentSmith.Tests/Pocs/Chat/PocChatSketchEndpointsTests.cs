using System.Net;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-14-666cc: a PoC conversation's sketches on pocs.write, addressed by session id — the screenshot and the
/// page for whoever may read the conversation (owner, co-maker), also once it is closed; the empty 404 for anyone else and
/// for a Work it out conversation; accept appends the MockRatified turn.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocChatSketchEndpointsTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private const string Page = "<!doctype html><h1>Welcome</h1>";
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task ShotAndHtml_ForOwnerAndCoMaker_AlsoOfAClosedConversation()
    {
        var session = await SeedAsync("sketch-read", withCoMaker: true, isOpen: false);
        await SketchAsync(session);

        foreach (var who in new[] { Ann, Bob })
        {
            var shot = await _client.CallAsync(who, HttpMethod.Get, $"/api/pocs/sketches/{session}/start-page/1/shot");
            var html = await _client.CallAsync(who, HttpMethod.Get, $"/api/pocs/sketches/{session}/start-page/1/html");

            shot.StatusCode.Should().Be(HttpStatusCode.OK, who);
            (await shot.Content.ReadAsByteArrayAsync()).Should().Equal(Jpeg);
            html.StatusCode.Should().Be(HttpStatusCode.OK, who);
            html.Content.Headers.ContentType!.MediaType.Should().Be("application/octet-stream", "the page is never served as a page");
            html.Headers.GetValues("Content-Security-Policy").Should().Contain("sandbox");
            (await html.Content.ReadAsStringAsync()).Should().Be(Page);
        }
    }

    [Fact]
    public async Task Shot_ForAStranger_OrOfAWorkItOutConversation_IsTheEmpty404()
    {
        var session = await SeedAsync("sketch-foreign");
        await SketchAsync(session);
        var design = await SeedAsync("sketch-design", origin: SpecDialogOrigin.Person);
        await SketchAsync(design);

        (await _client.CallAsync(Bob, HttpMethod.Get, $"/api/pocs/sketches/{session}/start-page/1/shot")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/sketches/{design}/start-page/1/shot")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a Work it out conversation is not this door's");
        (await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/sketches/{session}/start-page/accept", new { version = 1 })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Accept_ByTheOwner_AppendsTheMockRatifiedTurn()
    {
        var session = await SeedAsync("sketch-accept");
        await SketchAsync(session);

        var response = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/sketches/{session}/start-page/accept", new { version = 1 });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().SingleAsync(s => s.SessionId == session));
        var turn = SpecDialogSessionMapper.ReadTranscript(stored.TranscriptJson).Last();
        turn.Kind.Should().Be(SpecDialogTurnKind.MockRatified);
        turn.Mock!.SpecId.Should().Be("start-page");
        turn.Mock.Version.Should().Be(1);
        (await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/sketches/{session}/start-page/accept", new { version = 4 })).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a version the conversation does not hold");
    }

    [Fact]
    public async Task Accept_OfAClosedConversation_Is404_AndWhileAnotherHoldsTheWriterClaim_Is409_StoringNothing()
    {
        var closed = await SeedAsync("sketch-accept-closed", isOpen: false);
        await SketchAsync(closed);
        var held = await SeedAsync("sketch-accept-held", withCoMaker: true);
        await SketchAsync(held);
        await fixture.SeedAsync(async db =>
        {
            var session = await db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == held);
            (session.HolderId, session.HeldAtTicks) = ("ann-person", DateTimeOffset.UtcNow.UtcTicks);
            await db.SaveChangesAsync();
        });

        (await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/sketches/{closed}/start-page/accept", new { version = 1 })).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "an acceptance writes, so only into an open conversation");
        (await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/sketches/{held}/start-page/accept", new { version = 1 })).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "the message that follows could not be sent either");
        foreach (var id in new[] { closed, held })
        {
            var stored = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().SingleAsync(s => s.SessionId == id));
            SpecDialogSessionMapper.ReadTranscript(stored.TranscriptJson).Should().NotContain(t => t.Kind == SpecDialogTurnKind.MockRatified);
        }
    }

    private async Task SketchAsync(string sessionId)
    {
        var mocks = fixture.Server.Services.GetRequiredService<IConversationMocks>();
        var (version, _) = await mocks.AddAsync(sessionId, "start-page", Page, CancellationToken.None);
        await mocks.SetShotAsync(sessionId, version!.SetId, Jpeg, CancellationToken.None);
    }

    private async Task<string> SeedAsync(
        string name, bool withCoMaker = false, bool isOpen = true, string origin = SpecDialogOrigin.Poc)
    {
        Poc? poc = null;
        await fixture.SeedAsync(async db =>
        {
            poc = await PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann"));
            if (withCoMaker) db.Add(new PocMaker { PocId = poc.Id, Principal = "bob-person", Name = "Bob" });
            db.Add(new SpecDialogSession
            {
                SessionId = $"s-{name}", Platform = "dashboard", ChannelId = name, ThreadId = name, UserId = "ann-person",
                Project = "poc-ann", Origin = origin, PocId = origin == SpecDialogOrigin.Poc ? poc.Id : null, IsOpen = isOpen,
                LastActivityAt = DateTimeOffset.UtcNow,
                TranscriptJson = SpecDialogSessionMapper.WriteTranscript([new TranscriptTurn(TranscriptRole.User, "a visitor sign-in", DateTimeOffset.UtcNow)]),
            });
            await db.SaveChangesAsync();
        });
        return $"s-{name}";
    }
}
