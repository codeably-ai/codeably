using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Tests.Pocs.GitOps;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>2026-12-14-666cd: the preview runs with the PoC's own variables, as the deployment does — its plain variables in
/// poc-config, its secrets sealed beside the preview's; the preview's own names stay the preview's; the stamp moves with a
/// variable's name, kind or set time and never with a value.</summary>
public sealed class PocPreviewVariablesTests
{
    [Fact]
    public void Env_AddsThePocsPlainVariables_AndKeepsThePreviewsOwnNames()
    {
        var plain = PocPlainVariables.ToJson([
            new PocPlainVariable("LOG_LEVEL", "debug", "ann", DateTimeOffset.UnixEpoch),
            new PocPlainVariable(PocDatabaseVariables.Provider, "mine", "ann", DateTimeOffset.UnixEpoch),
            new PocPlainVariable(PocPreviewSecretNames.Dev, "0", "ann", DateTimeOffset.UnixEpoch),
        ]);
        var poc = PreviewRig.Subject() with { PlainVariablesJson = plain };

        var env = new PocPreviewEnv().For(poc, PocRenderRig.Target(), PreviewRig.Plan(), new PocPreviewConfig());

        env.Should().ContainSingle(v => v.Name == "LOG_LEVEL" && v.Value == "debug");
        env.Should().ContainSingle(v => v.Name == PocPreviewSecretNames.Dev).Which.Value.Should().Be("1");
        env.Should().NotContain(v => v.Name == PocDatabaseVariables.Provider, "the PoC keeps no database here, and DB_PROVIDER is never a person's");
    }

    [Fact]
    public async Task AppSecrets_SealsThePocsSecretsBesideThePreviews_ThePreviewsWin()
    {
        var values = Values(new() { ["MAPS_API_KEY"] = new("maps-value-1"), [PocPreviewSecretNames.SyncToken] = new("person-token") });
        var own = new Dictionary<string, SecretInput> { [PocPreviewSecretNames.SyncToken] = new("preview-token") };

        var (merged, app, refused) = await new PocPreviewAppSecrets(values).MergeAsync(7, own, default);

        refused.Should().BeNull();
        app.Should().Equal("MAPS_API_KEY");
        merged!.Keys.Should().BeEquivalentTo(["MAPS_API_KEY", PocPreviewSecretNames.SyncToken]);
        merged[PocPreviewSecretNames.SyncToken].Reveal().Should().Be("preview-token");
    }

    [Fact]
    public async Task AppSecrets_AnUnreadablePocSecret_RefusesNamingIt()
    {
        var values = new Mock<IPocVariableValues>();
        values.Setup(v => v.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(
            new Dictionary<string, SecretInput>(), new Dictionary<string, string> { ["MAPS_API_KEY"] = "another master key wraps it" }));

        var (merged, _, refused) = await new PocPreviewAppSecrets(values.Object).MergeAsync(7, new Dictionary<string, SecretInput>(), default);

        merged.Should().BeNull();
        refused.Should().Contain("MAPS_API_KEY").And.Contain("another master key wraps it");
    }

    [Fact]
    public async Task AppSecrets_AnUnreadableReservedName_IsNotThePocsToRefuse()
    {
        var values = new Mock<IPocVariableValues>();
        values.Setup(v => v.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(
            new Dictionary<string, SecretInput> { ["MAPS_API_KEY"] = new("maps-value-1") },
            new Dictionary<string, string> { [PocPreviewSecretNames.SyncToken] = "another master key wraps it" }));

        var (merged, app, refused) = await new PocPreviewAppSecrets(values.Object).MergeAsync(7, new Dictionary<string, SecretInput>(), default);

        refused.Should().BeNull();
        app.Should().Equal("MAPS_API_KEY");
        merged!.Keys.Should().Equal("MAPS_API_KEY");
    }

    [Fact]
    public async Task Stamp_LeavesAReservedNameOut()
    {
        var mine = new PocVariableState("MAPS_API_KEY", true, "ann", DateTimeOffset.UnixEpoch, true);
        var reserved = new PocVariableState(PocPreviewSecretNames.Dev, false, "ann", DateTimeOffset.UnixEpoch, true);

        var alone = await new PocVariablesStamp(States(mine)).OfAsync(7, default);
        var beside = await new PocVariablesStamp(States(mine, reserved)).OfAsync(7, default);

        beside.Should().Be(alone);
    }

    private static IPocVariableStates States(params PocVariableState[] held)
    {
        var states = new Mock<IPocVariableStates>();
        states.Setup(s => s.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(held);
        return states.Object;
    }

    [Fact]
    public async Task Stamp_MovesWithASetTime_NotWithoutOne()
    {
        var at = DateTimeOffset.UnixEpoch;
        var held = new List<PocVariableState> { new("MAPS_API_KEY", true, "ann", at, true) };
        var states = new Mock<IPocVariableStates>();
        states.Setup(s => s.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(() => held.ToList());
        var stamp = new PocVariablesStamp(states.Object);

        var first = await stamp.OfAsync(7, default);
        var again = await stamp.OfAsync(7, default);
        held[0] = held[0] with { SetAt = at.AddSeconds(1) };
        var changed = await stamp.OfAsync(7, default);

        first.Should().HaveLength(64).And.Be(again);
        changed.Should().NotBe(first);
    }

    [Fact]
    public void Template_RendersAppSecretsAsAList_AndTheChartReadsEachByName_TheGuardNone()
    {
        var template = new PocPreviewTemplate(new AgentSmith.Application.Services.Pocs.Pipeline.PocYamlFill());

        var file = template.Render(PocRenderRig.Target(), PocRenderRig.Source, new PocPreviewConfig(), ["MAPS_API_KEY", "OTHER_KEY"]);
        var deployment = template.RenderChart(PocRenderRig.Target()).Single(f => f.Name == "templates/deployment.yaml").Text;

        file.Text.Should().Contain("appSecrets: [\"MAPS_API_KEY\",\"OTHER_KEY\"]");
        var guard = deployment[deployment.IndexOf("- name: guard", StringComparison.Ordinal)..deployment.IndexOf("- name: app", StringComparison.Ordinal)];
        guard.Should().NotContain("appSecrets");
        var app = deployment[deployment.IndexOf("- name: app", StringComparison.Ordinal)..];
        app.Should().Contain("{{- range .Values.appSecrets }}").And.Contain("key: {{ . | quote }}").And.NotContain("envFrom:\n            - secretRef");
        template.RenderChart(PocRenderRig.Target()).Single(f => f.Name == "values.yaml").Text.Should().Contain("appSecrets: []");
    }

    private static IPocVariableValues Values(Dictionary<string, SecretInput> held)
    {
        var values = new Mock<IPocVariableValues>();
        values.Setup(v => v.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(held, new Dictionary<string, string>()));
        return values.Object;
    }
}
