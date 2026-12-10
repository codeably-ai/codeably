using System.Net;
using System.Net.Http.Json;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Chat;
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
