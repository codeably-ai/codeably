using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Services.Delegated;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>
/// 2026-12-20-7534d: the mail connector through the data layer, Graph stubbed — a folder outside the slice never reaches
/// Graph, a message is read only from the folder of the slice it is in, a filter value is escaped and the search quoted,
/// the person's token goes to Graph and nowhere else, and an agent gets the form only.
/// </summary>
public sealed class GraphMailConnectorTests
{
    private const string InboxId = "INBOX-ID";
    private readonly StubHttp _graph = new();
    private readonly DataLayerDoubles _d = new(DelegatedRig.MailConnection(), ["mailbox"]);

    public GraphMailConnectorTests()
    {
        _d.Delegated.Setup(a => a.RefusalAsync("ann-person", "mailbox", 7, It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        _d.Tokens.Setup(t => t.AccessForAsync("ann-person", It.IsAny<AgentSmith.Contracts.Models.ConfigStudio.McpServerEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DelegatedToken(new SecretInput("person-access-token"), null));
        _graph.Answer = request => request.RequestUri!.AbsolutePath.EndsWith("/mailFolders/inbox", StringComparison.Ordinal)
            ? StubHttp.Json($"{{\"id\":\"{InboxId}\"}}")
            : StubHttp.Json(Messages);
    }

    private const string Messages = "{\"value\":[{\"id\":\"m1\",\"from\":{\"emailAddress\":{\"address\":\"o'brien@example.test\"}},"
        + "\"toRecipients\":[{\"emailAddress\":{\"address\":\"support@example.test\"}}],\"subject\":\"Order\",\"receivedDateTime\":\"2026-12-20T08:00:00Z\","
        + "\"bodyPreview\":\"Hello\",\"hasAttachments\":true}],\"@odata.nextLink\":\"https://graph.microsoft.com/next\"}";

    [Fact]
    public async Task GraphMailConnector_FolderOutsideSlice_Refused()
    {
        var answer = await Layer().QueryAsync("mailbox", new DataQuery("Archive"), DataLayerDoubles.App(), default);

        answer.Kind.Should().Be(DataRefusalKind.Invalid);
        answer.Refusal.Should().Contain("'Archive'").And.Contain("mcp_servers.mailbox.slice");
        _graph.Requests.Should().BeEmpty("a folder outside the slice never reaches Graph");
    }

    [Fact]
    public async Task GraphMailConnector_ReadMessageOtherFolder_Refused()
    {
        _graph.Answer = request => request.RequestUri!.AbsolutePath.EndsWith("/mailFolders/inbox", StringComparison.Ordinal)
            ? StubHttp.Json($"{{\"id\":\"{InboxId}\"}}")
            : StubHttp.Json("{\"id\":\"m9\",\"parentFolderId\":\"PRIVATE-FOLDER-ID\",\"subject\":\"Salary\",\"body\":{\"content\":\"secret text\"}}");

        var answer = await Layer().QueryAsync("mailbox", Read("m9"), DataLayerDoubles.App(), default);

        answer.Kind.Should().Be(DataRefusalKind.Forbidden);
        answer.Value.Should().BeNull();
        answer.Refusal.Should().Contain("'m9'").And.Contain("'Inbox'").And.NotContain("secret text");
    }

    [Fact]
    public async Task GraphMailConnector_ReadMessageInFolder_AnswersTextBody_WithThePersonsToken()
    {
        _graph.Answer = request => request.RequestUri!.AbsolutePath.EndsWith("/mailFolders/inbox", StringComparison.Ordinal)
            ? StubHttp.Json($"{{\"id\":\"{InboxId}\"}}")
            : StubHttp.Json($"{{\"id\":\"m1\",\"parentFolderId\":\"{InboxId}\",\"subject\":\"Order\",\"body\":{{\"contentType\":\"text\",\"content\":\"Where is my order?\"}}}}");

        var answer = await Layer().QueryAsync("mailbox", Read("m1"), DataLayerDoubles.App(), default);

        answer.Value!.Rows.Should().ContainSingle().Which.Should().Equal("m1", "Order", "Where is my order?");
        _graph.Requests.Should().OnlyContain(r => r.Authorization == "Bearer person-access-token" && r.Url.Contains("/users/shared@example.test/"));
        _graph.Requests.Last().Prefer.Should().Contain("outlook.body-content-type=\"text\"");
        _d.Logged.Should().ContainSingle().Which.QueryJson.Should().Contain("\"mailbox\":\"shared@example.test\"")
            .And.Contain("\"folder\":\"Inbox\"").And.Contain("\"messageId\":\"m1\"").And.NotContain("person-access-token");
    }

    [Fact]
    public async Task GraphMailConnector_QuoteInFrom_Escaped()
    {
        var query = new DataQuery("Inbox", Filters: [Filter("from", "=", "o'brien@example.test"), Filter("received", ">=", "2026-12-01")],
            Limit: 5, Search: "he said \"refund\"");

        var answer = await Layer().QueryAsync("mailbox", query, DataLayerDoubles.App(), default);

        answer.IsAnswered.Should().BeTrue(answer.Refusal);
        var list = _graph.Requests.Last().Url;
        list.Should().Contain("$filter=from/emailAddress/address eq 'o''brien@example.test' and receivedDateTime ge 2026-12-01T00:00:00Z")
            .And.Contain("$search=\"he said \\\"refund\\\"\"").And.Contain("$top=5").And.Contain($"/mailFolders/{InboxId}/messages");
        answer.Value!.Columns.Should().Equal("id", "from", "to", "subject", "received", "preview", "has_attachments");
        answer.Value.Rows.Should().ContainSingle().Which.Should().Equal("m1", "o'brien@example.test", "support@example.test", "Order", "2026-12-20T08:00:00Z", "Hello", true);
        answer.Value.HasMore.Should().BeTrue();
    }

    [Fact]
    public async Task GraphMailConnector_BodyInAList_OrAnUnofferedFilter_Refused()
    {
        var body = await Layer().QueryAsync("mailbox", new DataQuery("Inbox", ["id", "body"]), DataLayerDoubles.App(), default);
        var subject = await Layer().QueryAsync("mailbox", new DataQuery("Inbox", Filters: [Filter("subject", "like", "%x%")]), DataLayerDoubles.App(), default);

        (body.Kind, subject.Kind).Should().Be((DataRefusalKind.Invalid, DataRefusalKind.Invalid));
        body.Refusal.Should().Contain("'body'", "the body is not a column of the form; a read of one message answers it");
        subject.Refusal.Should().Contain("mail filter");
    }

    [Fact]
    public async Task GraphMailConnector_Agent_FormOnly()
    {
        var described = await Layer().DescribeAsync("mailbox", DataLayerDoubles.Agent(), default);
        var queried = await Layer().QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.Agent(), default);

        described.Value!.Should().ContainSingle().Which.Columns.Select(c => c.Name).Should()
            .Equal("id", "from", "to", "subject", "received", "preview", "has_attachments");
        queried.Kind.Should().Be(DataRefusalKind.Forbidden);
        queried.Refusal.Should().Contain("form (describe) only");
        _graph.Requests.Should().BeEmpty("an agent never reads mail");
        _d.Tokens.Verify(t => t.AccessForAsync(It.IsAny<string>(), It.IsAny<AgentSmith.Contracts.Models.ConfigStudio.McpServerEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GraphMailConnector_OwnMailbox_ReadsMe()
    {
        _d.Entity = DelegatedRig.MailConnection(mailbox: null);

        await Layer().QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(), default);

        _graph.Requests.Should().OnlyContain(r => r.Url.StartsWith("https://graph.microsoft.com/v1.0/me/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GraphMailConnector_GraphRefuses_FailedNamingStatusNotToken()
    {
        _graph.Answer = _ => StubHttp.Json("{\"error\":{\"code\":\"ErrorAccessDenied\",\"message\":\"Access is denied.\"}}", HttpStatusCode.Forbidden);

        var answer = await Layer().QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(), default);

        answer.Kind.Should().Be(DataRefusalKind.Failed);
        answer.Refusal.Should().Contain("403").And.Contain("ErrorAccessDenied").And.NotContain("person-access-token");
        answer.Code.Should().Be(GraphMailRefusals.MailboxAccessDenied, "the refusal is recognised by its code, never by its words");
    }

    [Fact]
    public async Task GraphMailConnector_GraphRefusesOtherwise_NoRefusalCode()
    {
        _graph.Answer = _ => StubHttp.Json("{\"error\":{\"code\":\"ErrorItemNotFound\",\"message\":\"x\"}}", HttpStatusCode.NotFound);

        (await Layer().QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(), default)).Code.Should().BeNull();
    }

    private AgentSmith.Application.Services.Data.DataLayer Layer() => _d.Layer(new GraphMailConnector(
        new GraphMailClient(new HttpClient(_graph), NullLogger<GraphMailClient>.Instance), new GraphMailFilter(), new GraphMailRows()));

    private static DataQuery Read(string id) => new("Inbox", ["id", "subject"], [Filter("id", "=", id)]);

    private static DataFilter Filter(string column, string op, string value) => new(column, op, JsonSerializer.SerializeToElement(value));
}
