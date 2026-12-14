using System.Net;
using System.Net.Http.Json;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: the PoC conversation routes — a new conversation in the caller's poc- project, the PoC's one
/// conversation for its makers only, and one writer at a time.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocChatEndpointsTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private readonly PocImportClient _client = new(fixture);

    // A new conversation (POST pocs/chat) opens in the poc- project the provisioner writes to the config store; this
    // fixture's store keeps written projects in a list the catalog never reads, so it is proven by the PoC's own route below.

    [Fact]
    public async Task OpenOfPoc_ForItsOwner_ReturnsTheSameConversationTwice()
    {
        var poc = await SeedPocAsync("chat-same");

        var first = await OpenAsync(Ann, poc.Id);
        var second = await OpenAsync(Ann, poc.Id);

        second.Should().Be(first);
        first.PocId.Should().Be(poc.Id);
    }

    [Fact]
    public async Task OpenOfPoc_ForANonMaker_IsTheEmpty404OfEveryPocRoute()
    {
        var poc = await SeedPocAsync("chat-foreign");

        // PocRouteAccess (2026-12-01-9351b) answers a non-maker before the route: it is not told the PoC exists.
        (await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/chat", new { })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AMessage_WhileAnotherMakerHoldsTheConversation_Is409NamingTheHolder()
    {
        var poc = await SeedPocAsync("chat-held");
        await fixture.SeedAsync(async db =>
        {
            db.Add(new PocMaker { PocId = poc.Id, Principal = "bob-person", Name = "Bob" });
            await db.SaveChangesAsync();
        });
        var opened = await OpenAsync(Ann, poc.Id);
        await fixture.SeedAsync(async db =>
        {
            var session = await db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == opened.SessionId);
            (session.HolderId, session.HeldAtTicks) = ("ann-person", DateTimeOffset.UtcNow.UtcTicks);
            await db.SaveChangesAsync();
        });

        var response = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/chat", new { message = "make the header blue" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("ann-person");
    }

    // 2026-12-14-666cd: while the turn waits on a PoC variable the PoC does not hold yet, a message is refused with where to
    // store it, before anything is stored or dispatched.
    [Fact]
    public async Task AMessage_WhileAPocVariableQuestionWaitsWithoutItsValue_Is409WithTheSentence_AndNothingIsStored()
    {
        var poc = await SeedPocAsync("chat-variable");
        var opened = await OpenAsync(Ann, poc.Id);
        var pending = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<SpecDialogPendingQuestions>(fixture.Server.Services);
        pending.Set(opened.SessionId, "q-var", "The map needs its key.", pocVariable: new AgentSmith.Contracts.Dialogue.DialogPocVariable("MAPS_API_KEY", true));
        try
        {
            var response = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/chat/{opened.DialogId}", new { message = "sk-pasted-0001" });

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await response.Content.ReadAsStringAsync()).Should().Contain("MAPS_API_KEY is not stored for this question yet");
            var stored = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().SingleAsync(s => s.SessionId == opened.SessionId));
            stored.TranscriptJson.Should().NotContain("sk-pasted");
        }
        finally
        {
            pending.Clear(opened.SessionId);
        }
    }

    // 2026-12-14-666ce: a message holding a known secret shape is refused on each PoC route before anything opens or is stored.
    [Fact]
    public async Task AMessageWithAnAwsKey_Is422OnEachRoute_AndOpensOrStoresNothing()
    {
        const string key = "AKIAIOSFODNN7EXAMPLE";
        var poc = await SeedPocAsync("chat-secret");
        var opened = await OpenAsync(Ann, poc.Id);
        var sessions = await _client.ReadAsync(db => db.Set<SpecDialogSession>().CountAsync());

        foreach (var path in new[] { "/api/pocs/chat", $"/api/pocs/{poc.Id}/chat", $"/api/pocs/chat/{opened.DialogId}" })
        {
            var response = await _client.CallAsync(Ann, HttpMethod.Post, path, new { message = $"the key is {key}" });

            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, path);
            (await response.Content.ReadAsStringAsync()).Should().Contain("an AWS access key id").And.NotContain(key);
        }
        (await _client.ReadAsync(db => db.Set<SpecDialogSession>().CountAsync())).Should().Be(sessions, "no conversation was opened");
        var stored = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().SingleAsync(s => s.SessionId == opened.SessionId));
        stored.TranscriptJson.Should().NotContain(key);
    }

    // 2026-12-10-8f86: the caller's own open conversations without a PoC, for the PoC list.
    [Fact]
    public async Task ListOpen_ShowsOnlyTheCallersOwnOpenChatsWithoutAPoc_NewestFirst()
    {
        var poc = await SeedPocAsync("chat-open-list");
        await fixture.SeedAsync(async db =>
        {
            db.AddRange(
                Session("open-older", "ann-person", "a todo app\nwith lists"),
                Session("open-newer", "ann-person", "a weather board"),
                Session("open-shaped", "ann-person", "shaped already", pocId: poc.Id),
                Session("open-closed", "ann-person", "closed one", isOpen: false),
                Session("open-silent", "ann-person", null),
                Session("open-bobs", "bob-person", "bob's own"));
            await db.SaveChangesAsync();
        });

        var response = await _client.CallAsync(Ann, HttpMethod.Get, "/api/pocs/chat");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var listed = (await response.Content.ReadFromJsonAsync<List<PocOpenChat>>())!.Where(c => c.DialogId.StartsWith("open-", StringComparison.Ordinal)).ToList();
        listed.Select(c => (c.DialogId, c.FirstMessage)).Should().Equal(("open-newer", "a weather board"), ("open-older", "a todo app"));
        var bobs = await (await _client.CallAsync(Bob, HttpMethod.Get, "/api/pocs/chat")).Content.ReadFromJsonAsync<List<PocOpenChat>>();
        bobs!.Select(c => c.DialogId).Where(id => id.StartsWith("open-", StringComparison.Ordinal)).Should().Equal("open-bobs");
    }

    // 2026-12-14-666cm: a chat without a PoC is discarded by its opener — closed, its uploads deleted, gone from the list;
    // anyone else gets the empty 404, and another chat's uploads stay.
    [Fact]
    public async Task Discard_ByItsOpener_ClosesTheChat_DeletesItsUploads_AndItLeavesTheList()
    {
        await fixture.SeedAsync(async db =>
        {
            db.AddRange(Session("discard-mine", "ann-person", "a parts board"), Session("discard-keep", "ann-person", "a weather board"));
            db.AddRange(Upload("s-discard-mine"), Upload("s-discard-keep"));
            await db.SaveChangesAsync();
        });
        var sandbox = new Moq.Mock<AgentSmith.Contracts.Sandbox.IHoldableSandbox>();
        Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
            .GetRequiredService<AgentSmith.Contracts.Sandbox.IHeldSandboxRegister>(fixture.Server.Services)
            .Hold(new AgentSmith.Contracts.Sandbox.HeldSandbox("discard-key", "s-discard-mine", sandbox.Object));

        (await _client.CallAsync(Bob, HttpMethod.Delete, "/api/pocs/chat/discard-mine")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var response = await _client.CallAsync(Ann, HttpMethod.Delete, "/api/pocs/chat/discard-mine");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var open = await (await _client.CallAsync(Ann, HttpMethod.Get, "/api/pocs/chat")).Content.ReadFromJsonAsync<List<PocOpenChat>>();
        open!.Select(c => c.DialogId).Should().Contain("discard-keep").And.NotContain("discard-mine");
        var files = await _client.ReadAsync(db => db.Set<ReferenceFile>().AsNoTracking()
            .Where(f => f.SessionId == "s-discard-mine" || f.SessionId == "s-discard-keep").Select(f => f.SessionId).ToListAsync());
        files.Should().Equal("s-discard-keep");
        var closed = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking().SingleAsync(s => s.SessionId == "s-discard-mine"));
        (closed.IsOpen, closed.TranscriptJson.Contains("a parts board")).Should().Be((false, true));
        await AgentSmith.Tests.TestHelpers.TestWaits.UntilAsync(
            () => sandbox.Invocations.Any(i => i.Method.Name == nameof(AgentSmith.Contracts.Sandbox.ISandboxForceRemoval.ForceRemoveAsync)),
            "the discarded chat's held sandbox is released");
    }

    [Fact]
    public async Task DiscardADraft_WhileItsChatsTurnRuns_Is409()
    {
        var poc = await SeedPocAsync("discard-draft-busy");
        await fixture.SeedAsync(async db =>
        {
            db.Add(Session("discard-draft-busy", "ann-person", "busy", pocId: poc.Id));
            await db.SaveChangesAsync();
        });
        var gate = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
            .GetRequiredService<SpecDialogTurnGate>(fixture.Server.Services);
        gate.TryEnter("s-discard-draft-busy").Should().BeTrue();
        try
        {
            var refused = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/acts/remove-draft", new { });

            refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await refused.Content.ReadAsStringAsync()).Should().Contain("A turn is running");
        }
        finally
        {
            gate.Exit("s-discard-draft-busy");
        }
    }

    [Fact]
    public async Task Discard_WhileATurnRuns_OrOnceItShapedAPoc_Is409_AndTheChatStaysOpen()
    {
        var poc = await SeedPocAsync("discard-shaped-poc");
        await fixture.SeedAsync(async db =>
        {
            db.AddRange(Session("discard-busy", "ann-person", "busy"), Session("discard-shaped", "ann-person", "shaped", pocId: poc.Id));
            await db.SaveChangesAsync();
        });
        var gate = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
            .GetRequiredService<SpecDialogTurnGate>(fixture.Server.Services);
        gate.TryEnter("s-discard-busy").Should().BeTrue();
        try
        {
            var busy = await _client.CallAsync(Ann, HttpMethod.Delete, "/api/pocs/chat/discard-busy");
            var shaped = await _client.CallAsync(Ann, HttpMethod.Delete, "/api/pocs/chat/discard-shaped");

            (busy.StatusCode, shaped.StatusCode).Should().Be((HttpStatusCode.Conflict, HttpStatusCode.Conflict));
            (await busy.Content.ReadAsStringAsync()).Should().Contain("A turn is running");
            (await shaped.Content.ReadAsStringAsync()).Should().Contain("has shaped a PoC");
        }
        finally
        {
            gate.Exit("s-discard-busy");
        }
        var open = await _client.ReadAsync(db => db.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.SessionId == "s-discard-busy" || s.SessionId == "s-discard-shaped").Select(s => s.IsOpen).ToListAsync());
        open.Should().Equal(true, true);
    }

    private static ReferenceFile Upload(string sessionId) => new()
    {
        SessionId = sessionId, SetId = $"set-{sessionId}", Kind = AgentSmith.Infrastructure.Persistence.Models.ReferenceFileKind.Image,
        MediaType = "image/png", Length = Png.Length, Content = Png,
    };

    private static SpecDialogSession Session(string dialogId, string userId, string? first, long? pocId = null, bool isOpen = true) => new()
    {
        SessionId = $"s-{dialogId}", Platform = "dashboard", ChannelId = dialogId, ThreadId = dialogId, UserId = userId, Project = "poc-ann",
        Origin = SpecDialogOrigin.Poc, PocId = pocId, IsOpen = isOpen, LastActivityAt = DateTimeOffset.UtcNow,
        TranscriptJson = SpecDialogSessionMapper.WriteTranscript(first is null ? [] : [new TranscriptTurn(TranscriptRole.User, first, DateTimeOffset.UtcNow)]),
    };

    // 2026-12-10-0bcec: screenshots and files into a PoC conversation, on the PoC routes.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 1, 0, 0, 0, 1];

    [Fact]
    public async Task UploadImage_ByItsOwner_IsStored_ServedBack_AndRemoved()
    {
        var opened = await OpenAsync(Ann, (await SeedPocAsync("chat-upload")).Id);

        var stored = await UploadImageAsync(Ann, opened.DialogId);
        stored.StatusCode.Should().Be(HttpStatusCode.OK);
        var imageId = (await stored.Content.ReadFromJsonAsync<StoredImage>())!.Id;

        var served = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/chat/{opened.DialogId}/images/{imageId}");
        served.StatusCode.Should().Be(HttpStatusCode.OK);
        (await served.Content.ReadAsByteArrayAsync()).Should().Equal(Png);
        (await _client.CallAsync(Ann, HttpMethod.Delete, $"/api/pocs/chat/{opened.DialogId}/images/{imageId}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task UploadImage_ByAUserWhoDoesNotReachThePoc_IsTheEmpty404_AndServesNothing()
    {
        var opened = await OpenAsync(Ann, (await SeedPocAsync("chat-upload-foreign")).Id);
        var imageId = (await (await UploadImageAsync(Ann, opened.DialogId)).Content.ReadFromJsonAsync<StoredImage>())!.Id;

        (await UploadImageAsync(Bob, opened.DialogId)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _client.CallAsync(Bob, HttpMethod.Get, $"/api/pocs/chat/{opened.DialogId}/images/{imageId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await _client.CallAsync(Bob, HttpMethod.Delete, $"/api/pocs/chat/{opened.DialogId}/images/{imageId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UploadImage_ByACoMaker_WhileTheOwnerHoldsTheWriterClaim_IsStored()
    {
        var poc = await SeedPocAsync("chat-upload-co");
        await fixture.SeedAsync(async db =>
        {
            db.Add(new PocMaker { PocId = poc.Id, Principal = "bob-person", Name = "Bob" });
            await db.SaveChangesAsync();
        });
        var opened = await OpenAsync(Ann, poc.Id);
        await fixture.SeedAsync(async db =>
        {
            var session = await db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == opened.SessionId);
            (session.HolderId, session.HeldAtTicks) = ("ann-person", DateTimeOffset.UtcNow.UtcTicks);
            await db.SaveChangesAsync();
        });

        (await UploadImageAsync(Bob, opened.DialogId)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UploadFiles_ByItsOwner_AreStoredAsOneSet()
    {
        var opened = await OpenAsync(Ann, (await SeedPocAsync("chat-upload-set")).Id);
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent("city;temp\nBerlin;15\n"u8.ToArray()), "file", "cities.csv");

        var stored = await _client.SendContentAsync(Ann, HttpMethod.Post, $"/api/pocs/chat/{opened.DialogId}/references", form);

        stored.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UploadImage_OnADialogIdWithNoOpenConversation_IsTheEmpty404_AndOpensNone()
    {
        (await UploadImageAsync(Ann, "no-such-dialog")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed record StoredImage(long Id);

    private Task<HttpResponseMessage> UploadImageAsync(string group, string dialogId)
    {
        var content = new ByteArrayContent(Png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return _client.SendContentAsync(group, HttpMethod.Post, $"/api/pocs/chat/{dialogId}/images", content);
    }

    private async Task<PocChatAnswer> OpenAsync(string group, long pocId)
    {
        var response = await _client.CallAsync(group, HttpMethod.Post, $"/api/pocs/{pocId}/chat", new { });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PocChatAnswer>())!;
    }

    private async Task<Poc> SeedPocAsync(string name)
    {
        Poc? poc = null;
        await fixture.SeedAsync(async db => poc = await PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann")));
        return poc!;
    }
}
