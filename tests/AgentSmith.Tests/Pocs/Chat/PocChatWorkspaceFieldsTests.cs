using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PreviewRow = AgentSmith.Infrastructure.Persistence.Entities.Preview;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3g: what the Chat a PoC workspace and the PoCs page read — a PoC whose first revision was an
/// upload is from a ZIP, one whose first revision is a Publish from its branch (or that has none) is not; the preview state
/// and the latest revision ride the detail; the card says whether the caller may change the PoC; the PoC conversation's
/// view names its PoC.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocChatWorkspaceFieldsTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Detail_FromZip_PreviewState_AndLatestRevision_FollowTheRows()
    {
        var zip = await SeedPocAsync("ws-zip", PocRevisionSources.Upload);
        var chat = await SeedPocAsync("ws-chat", PocRevisionSources.Branch, PocPreviewStates.Awake);
        var draft = await SeedPocAsync("ws-draft", null);

        var zipDetail = await DetailAsync(zip.Id);
        var chatDetail = await DetailAsync(chat.Id);
        var draftDetail = await DetailAsync(draft.Id);

        zipDetail.GetProperty("fromZip").GetBoolean().Should().BeTrue();
        zipDetail.GetProperty("latestRevision").GetInt32().Should().Be(1);
        chatDetail.GetProperty("fromZip").GetBoolean().Should().BeFalse("its first revision was a Publish from its branch");
        chatDetail.GetProperty("previewState").GetString().Should().Be(PocPreviewStates.Awake);
        draftDetail.GetProperty("fromZip").GetBoolean().Should().BeFalse();
        draftDetail.GetProperty("latestRevision").ValueKind.Should().Be(JsonValueKind.Null);
        draftDetail.GetProperty("previewState").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task List_CarriesFromZip_PreviewState_AndWhetherTheCallerMayChangeIt()
    {
        var mine = await SeedPocAsync("ws-list-mine", PocRevisionSources.Upload, PocPreviewStates.Waking);

        var ann = await ListAsync(Ann);
        var operators = await ListAsync(Operators);

        var row = ann.EnumerateArray().Single(p => p.GetProperty("id").GetInt64() == mine.Id);
        row.GetProperty("fromZip").GetBoolean().Should().BeTrue();
        row.GetProperty("previewState").GetString().Should().Be(PocPreviewStates.Waking);
        row.GetProperty("mayChange").GetBoolean().Should().BeTrue("Ann owns it");
        operators.EnumerateArray().Single(p => p.GetProperty("id").GetInt64() == mine.Id).GetProperty("mayChange").GetBoolean()
            .Should().BeFalse("an operator reads PoCs and makes none");
    }

    [Fact]
    public async Task ThePocConversationsView_ReadOnPocsWrite_NamesItsPoc_AndNoProjects()
    {
        var poc = await SeedPocAsync("ws-view", null);
        var answer = await OpenAsync(poc.Id);

        var view = await JsonAsync(await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/chat/{answer.DialogId}"));

        view.GetProperty("session").GetProperty("pocId").GetInt64().Should().Be(poc.Id);
        view.GetProperty("projects").GetArrayLength().Should().Be(0, "the installation's projects are not a PoC maker's to see");
    }

    [Fact]
    public async Task ThePocConversation_ForAnotherPerson_IsTheEmpty404_ToReadAndToWrite()
    {
        var poc = await SeedPocAsync("ws-foreign", null);
        var answer = await OpenAsync(poc.Id);

        var read = await _client.CallAsync(Bob, HttpMethod.Get, $"/api/pocs/chat/{answer.DialogId}");
        var write = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/chat/{answer.DialogId}", new { message = "hello" });
        var unknown = await _client.CallAsync(Ann, HttpMethod.Get, "/api/pocs/chat/poc-chat-none");

        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        write.StatusCode.Should().Be(HttpStatusCode.NotFound);
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AMessageByDialogId_WhileAnotherMakerHoldsTheConversation_Is409NamingTheHolder_AnEmptyOneIs400()
    {
        var poc = await SeedPocAsync("ws-held", null);
        await fixture.SeedAsync(async db =>
        {
            db.Add(new PocMaker { PocId = poc.Id, Principal = "bob-person", Name = "Bob" });
            await db.SaveChangesAsync();
        });
        var answer = await OpenAsync(poc.Id);
        await fixture.SeedAsync(async db =>
        {
            var session = await db.Set<SpecDialogSession>().SingleAsync(s => s.SessionId == answer.SessionId);
            (session.HolderId, session.HeldAtTicks) = ("ann-person", DateTimeOffset.UtcNow.UtcTicks);
            await db.SaveChangesAsync();
        });

        var held = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/chat/{answer.DialogId}", new { message = "make it blue" });
        var empty = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/chat/{answer.DialogId}", new { message = " " });

        held.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await held.Content.ReadAsStringAsync()).Should().Contain("ann-person");
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<PocChatAnswer> OpenAsync(long pocId)
    {
        var opened = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{pocId}/chat", new { });
        opened.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await opened.Content.ReadFromJsonAsync<PocChatAnswer>())!;
    }

    private async Task<JsonElement> DetailAsync(long pocId)
    {
        var response = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{pocId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await JsonAsync(response);
    }

    private async Task<JsonElement> ListAsync(string group)
    {
        var response = await _client.CallAsync(group, HttpMethod.Get, "/api/pocs");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await JsonAsync(response)).GetProperty("pocs");
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<Poc> SeedPocAsync(string name, string? firstRevisionSource, string? previewState = null)
    {
        Poc? poc = null;
        await fixture.SeedAsync(async db =>
        {
            poc = await PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann"));
            if (previewState is not null) db.Add(new PreviewRow { PocId = poc.Id, State = previewState }); // 2026-12-21-20d2
            await db.SaveChangesAsync();
            if (firstRevisionSource is null) return;
            db.Add(new PocRevision
            {
                PocId = poc.Id, Number = 1, UploadSession = "s", UploadId = $"{name}-1", State = PocRevisionStates.Built,
                Actor = "ann-person", Source = firstRevisionSource,
            });
            await db.SaveChangesAsync();
        });
        return poc!;
    }
}
