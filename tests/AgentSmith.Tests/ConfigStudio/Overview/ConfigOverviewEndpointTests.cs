using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: GET /api/config/overview on an enforcing server — an admin gets every section in the camelCase shape
/// the dashboard reads, each PoC with its latest scan; a caller without config.read is refused; with the pocs switch off
/// the PoC section is null.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class ConfigOverviewEndpointTests(PocsAuthorityFixture fixture) : IClassFixture<PocsAuthorityFixture>
{
    private const string Route = "/api/config/overview";

    [Fact]
    public async Task Overview_Admin_GetsEverySectionAndEachPocsLatestScan()
    {
        await fixture.SeedAsync(async db =>
        {
            var poc = await PocRows.AddAsync(db, PocRows.Poc("scan-todo", "poc-ann"));
            db.Add(new PocRevision
            {
                PocId = poc.Id, Number = 1, UploadSession = "s", UploadId = "u1", State = "blocked", Actor = "a",
                BlockedStage = PocScanStages.Code, VerdictJson = new PocScanVerdict([Finding("a"), Finding("b")], []).ToJson(),
                OverruledIdsJson = PocOverruledIds.Empty.Append(PocScanStages.Code, ["a"]).ToJson(),
            });
            await db.SaveChangesAsync();
        });

        var root = await ReadAsync(Admins);

        root.EnumerateObject().Select(p => p.Name).Should()
            .Equal("references", "discovery", "activity", "runsInUse", "webhooks", "pocs", "secrets");
        root.GetProperty("activity").ValueKind.Should().Be(JsonValueKind.Array);
        root.GetProperty("webhooks").EnumerateArray().First().EnumerateObject().Select(p => p.Name).Should()
            .Equal("platform", "secretConfigured", "lastReceivedAt");
        var poc = root.GetProperty("pocs").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "scan-todo");
        poc.EnumerateObject().Select(p => p.Name).Should().Equal(
            "id", "name", "target", "project", "state", "rollout", "daysLeft", "expired", "scanBlocked", "scanBlocks");
        poc.GetProperty("scanBlocked").GetBoolean().Should().BeTrue();
        poc.GetProperty("scanBlocks").GetInt32().Should().Be(1, "a was overruled");
    }

    [Fact]
    public async Task Overview_ReaderWithoutConfigRead_IsForbidden()
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(Readers, Route));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Overview_PocsSwitchOff_PocSectionIsNull()
    {
        fixture.Pocs.Enabled = false;
        try
        {
            (await ReadAsync(Admins)).GetProperty("pocs").ValueKind.Should().Be(JsonValueKind.Null);
        }
        finally
        {
            fixture.Pocs.Enabled = true;
        }
    }

    private async Task<JsonElement> ReadAsync(string group)
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(group, Route));
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static PocScanFinding Finding(string id) =>
        new(id, PocScanFindingKinds.Vulnerability, "rule", "f", null, "t", "d", null, null, []);
}
