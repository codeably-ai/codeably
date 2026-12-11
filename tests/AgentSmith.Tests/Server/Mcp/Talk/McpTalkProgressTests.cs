using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>
/// 2026-12-11-470dd: request-bound progress on the stateless Streamable HTTP endpoint — a talk call that sends a
/// progressToken receives each milestone of the running turn as notifications/progress on its own event stream before its
/// result; one without a token receives none.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class McpTalkProgressTests(McpTalkProgressFixture fixture) : IClassFixture<McpTalkProgressFixture>
{
    [Fact]
    public async Task Talk_WithAProgressToken_StreamsTheMilestonesBeforeItsResult()
    {
        var dialog = await RunningTurnAsync();

        var messages = await TalkAsync(dialog, new JsonObject { ["progressToken"] = "p-1" });

        var progress = messages.TakeWhile(m => m["method"]?.GetValue<string>() == "notifications/progress").ToList();
        progress.Select(m => m["params"]!["message"]!.GetValue<string>()).Should().Equal(
            "Draft file written: spec.yaml", "reviewer started", "reviewer review verdict: BUILD");
        progress.Select(m => m["params"]!["progressToken"]!.GetValue<string>()).Should().AllBe("p-1");
        progress.Select(m => m["params"]!["progress"]!.GetValue<double>()).Should().Equal(1, 2, 3);
        messages.Last()["result"].Should().NotBeNull("the result follows its progress on the same stream");
    }

    [Fact]
    public async Task Talk_WithoutAToken_ReceivesNoProgress()
    {
        var dialog = await RunningTurnAsync();

        var messages = await TalkAsync(dialog, meta: null);

        messages.Should().ContainSingle().Which["result"].Should().NotBeNull();
    }

    // An open conversation of the caller with a turn computing on this server, three milestones in its steps.
    private async Task<string> RunningTurnAsync()
    {
        var dialog = "d-" + Guid.NewGuid().ToString("N")[..16];
        var session = Guid.NewGuid().ToString("N")[..8];
        await fixture.SeedAsync(async db =>
        {
            db.Add(new SpecDialogSession
            {
                SessionId = session, Platform = DispatcherDefaults.PlatformDashboard, ThreadId = dialog, ChannelId = dialog,
                UserId = $"{AlphaTeam}-person", Project = "alpha", LastActivityAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        var turn = fixture.Server.Services.GetRequiredService<SpecDialogTurnGate>().Begin(session);
        foreach (var (kind, name, detail) in new[]
        {
            ("tool", "read_file", "README.md"), ("tool", "write_file", "spec.yaml"),
            ("tool", "reviewer › read_file", "spec.yaml"), ("model", "reviewer › gpt", "Verdict: BUILD"),
        })
            turn.Keep(new SpecDialogActivityPush(dialog, kind, name, detail, turn.Now, turn.Next(), turn.StartedAt));
        return dialog;
    }

    // Every JSON-RPC message of the call's event stream, in the order it was sent.
    private async Task<IReadOnlyList<JsonObject>> TalkAsync(string dialog, JsonObject? meta)
    {
        var parameters = new JsonObject { ["name"] = "talk", ["arguments"] = new JsonObject { ["conversation"] = dialog, ["since"] = 0 } };
        if (meta is not null) parameters["_meta"] = meta;
        var bearer = fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", AlphaTeam)], subject: $"{AlphaTeam}-person");
        var response = await fixture.Server.Client.SendAsync(
            McpWire.Request("tools/call", JsonSerializer.Deserialize<JsonElement>(parameters.ToJsonString()), bearer, McpWorkItOutHostExtensions.EndpointPath));
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");
        var text = await response.Content.ReadAsStringAsync();
        return [.. text.Split('\n').Where(l => l.StartsWith("data:", StringComparison.Ordinal))
            .Select(l => JsonNode.Parse(l[5..].Trim())!.AsObject())];
    }
}
