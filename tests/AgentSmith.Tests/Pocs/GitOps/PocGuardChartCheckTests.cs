using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-21-0b32: Check template's items guard (codeably's chart, current, the app template placing the
/// guard's values) and network_policy (a TCP connect from codeably's pod to a guarded PoC's Service).</summary>
public sealed class PocGuardChartCheckTests
{
    private readonly FakeGitOpsBranch _branch = new();
    private static readonly PocAppTemplateDefaults Defaults = new(new PocYamlFill());

    [Fact]
    public async Task PocGuardChartCheck_OperatorChart_Warns()
    {
        _branch.Files["poc-template/chart/Chart.yaml"] = "apiVersion: v2\nname: mine\n";

        var item = await Check(PocRenderRig.StarterTemplate());

        item.Should().Match<PocTemplateCheckItem>(i => i.Key == "guard" && !i.Ok);
        item.Sentence.Should().Contain("not codeably's guarded chart").And.Contain("runs Install on target");
    }

    [Fact]
    public async Task PocGuardChartCheck_CodeablysAndCurrent_Holds()
    {
        Hold();

        (await Check(PocRenderRig.StarterTemplate())).Ok.Should().BeTrue();
    }

    [Fact]
    public async Task PocGuardChartCheck_AnExtraFileInTheChart_Warns()
    {
        Hold();
        _branch.Files["poc-template/chart/templates/extra.yaml"] = "kind: Service\n";

        (await Check(PocRenderRig.StarterTemplate())).Sentence.Should().Contain("templates/extra.yaml");
    }

    [Fact]
    public async Task PocGuardChartCheck_ATemplatePlacingSealedVariables_Warns()
    {
        Hold();
        var starter = PocRenderRig.StarterTemplate().Files[0];
        var template = new PocTemplate([starter with { Text = starter.Text.Replace("optional: true", "optional: true\n        x: {sealed_variables}", StringComparison.Ordinal) }], []);

        (await Check(template)).Sentence.Should().Contain("{sealed_variables}");
    }

    [Theory]
    [InlineData(PocServiceConnectAnswer.Answered, false, "does not enforce")]
    [InlineData(PocServiceConnectAnswer.Blocked, true, "is enforced")]
    [InlineData(PocServiceConnectAnswer.NoDns, true, "unprovable")]
    public async Task PocNetworkPolicyProbe_Answered_Warns(PocServiceConnectAnswer answer, bool ok, string said)
    {
        var store = new FakeGitOpsStore();
        store.Poc = store.Poc with { GuardState = PocGuardStates.Verified };
        string? host = null;
        var connect = new Mock<IPocServiceConnect>();
        connect.Setup(c => c.ConnectAsync(It.IsAny<string>(), 80, It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .Callback<string, int, TimeSpan, CancellationToken>((h, _, _, _) => host = h).ReturnsAsync(answer);

        var item = await new PocNetworkPolicyProbe(store, connect.Object, Source()).CheckAsync(PocRenderRig.Target(), default);

        (item.Key, item.Ok).Should().Be(("network_policy", ok));
        item.Sentence.Should().Contain(said);
        host.Should().Be("app.poc-shop.svc.cluster.local");
    }

    [Fact]
    public async Task PocNetworkPolicyProbe_NoGuardedPoc_IsUnprovable()
    {
        var connect = new Mock<IPocServiceConnect>(MockBehavior.Strict);

        var item = await new PocNetworkPolicyProbe(new FakeGitOpsStore(), connect.Object, Source()).CheckAsync(PocRenderRig.Target(), default);

        (item.Ok, item.Sentence.Contains("unprovable", StringComparison.Ordinal)).Should().Be((true, true));
    }

    private static PocsConfigSource Source()
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        return new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
    }

    private void Hold()
    {
        foreach (var file in Defaults.RenderChart(PocRenderRig.Target())) _branch.Files[$"poc-template/chart/{file.Name}"] = file.Text;
    }

    private async Task<PocTemplateCheckItem> Check(PocTemplate template)
    {
        var repo = new RepoConnection { Name = "poc-ops", Type = RepoType.GitHub, Url = "https://github.com/example/poc-ops" };
        await using var tree = await _branch.OpenAsync(repo, PocRenderRig.Target(), ["poc-template/chart/"], default);
        return await new PocGuardChartCheck(Defaults).CheckAsync(tree, PocRenderRig.Target(), template, 500, default);
    }
}
