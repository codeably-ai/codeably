using System.Text.Json;
using AgentSmith.Contracts.Data;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534f: every data-layer call is recorded before its answer leaves — the caller, the connection and its
/// environment, the query as sent, the rows and the outcome; a refusal with its reason; and a read whose entry cannot be
/// written is refused (fail closed).</summary>
public sealed class DataAccessLogTests
{
    private static DataQuery Orders() => new("public.orders", ["id", "email"]);

    [Fact]
    public async Task DataLayer_AnsweredQuery_RecordsOneEntryWithCaller()
    {
        var d = new DataLayerDoubles();

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.App(), default);

        answer.IsAnswered.Should().BeTrue();
        var entry = d.Logged.Should().ContainSingle().Subject;
        (entry.Connection, entry.Environment, entry.Action, entry.Outcome, entry.RowCount, entry.Refusal)
            .Should().Be((DataLayerDoubles.Connection, "prod", DataAccessWords.Query, DataAccessWords.Answered, 1, (string?)null));
        (entry.Caller.PocId, entry.Caller.Principal, entry.Caller.PersonName).Should().Be((7L, "ann-person", "Ann"));
        JsonDocument.Parse(entry.QueryJson!).RootElement.GetProperty("table").GetString().Should().Be("public.orders");
    }

    [Fact]
    public async Task DataLayer_AgentDescribe_RecordsRunAndAgent()
    {
        var d = new DataLayerDoubles();

        await d.Layer().DescribeAsync(DataLayerDoubles.Connection, DataLayerDoubles.Agent(), default);

        var entry = d.Logged.Should().ContainSingle().Subject;
        (entry.Action, entry.QueryJson, entry.Caller.RunId, entry.Caller.AgentId, DataAccessWords.KindOf(entry.Caller))
            .Should().Be((DataAccessWords.Describe, (string?)null, "run-1", "builder", DataAccessWords.Agent));
    }

    [Fact]
    public async Task DataLayer_RefusedQuery_RecordsRefusalReason()
    {
        var d = new DataLayerDoubles();

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, new DataQuery("public.users"), DataLayerDoubles.App(), default);

        var entry = d.Logged.Should().ContainSingle().Subject;
        (entry.Outcome, entry.RowCount).Should().Be((DataAccessWords.Refused, (int?)null));
        entry.Refusal.Should().Be(answer.Refusal).And.Contain("'public.users'");
    }

    [Fact]
    public async Task DataLayer_LogWriteFails_RefusesTheRead()
    {
        var d = new DataLayerDoubles { LogFails = true };

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.App(), default);

        answer.IsAnswered.Should().BeFalse("an access that is not recorded does not happen");
        answer.Value.Should().BeNull();
        (answer.Kind, answer.Refusal).Should().Be((DataRefusalKind.Failed, $"{AgentSmith.Application.Services.Data.DataAccessRecorder.NotRecorded}."));
    }

    [Fact]
    public async Task DataLayer_NoDatabase_RefusesTheReadNamingWhy()
    {
        var d = new DataLayerDoubles();
        var recorder = new AgentSmith.Application.Services.Data.DataAccessRecorder(new AgentSmith.Application.Services.Data.NoDataAccessLog(),
            d.Store.Object, TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentSmith.Application.Services.Data.DataAccessRecorder>.Instance);
        var attempt = recorder.Begin(DataLayerDoubles.Connection, DataLayerDoubles.App(), DataAccessWords.Query, Orders());

        var refusal = await recorder.RecordAsync(attempt, null, 1, default);

        refusal.Should().Contain("no database to keep the access log in");
    }
}
