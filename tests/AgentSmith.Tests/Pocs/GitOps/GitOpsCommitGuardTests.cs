using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: the GitOps commit fails closed — a PoC that signs people in and would run is rendered only behind
/// codeably's guard (adopted, current chart; guard placeholders placed; POC_GUARD_KEY sealed; a guard image recorded), else
/// refused naming Adopt; a public PoC and a stop render as before.
/// </summary>
public sealed class GitOpsCommitGuardTests
{
    private readonly GitOpsCommitRig _rig = new();

    [Fact]
    public async Task GitOpsCommit_NamedOnUnadoptedChart_RefusedNamingAdopt()
    {
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };

        var result = await _rig.RunAsync(GuardSeal());

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("Adopt chart").And.Contain("signs people in (named)");
        _rig.Branch.Writes.Should().BeEmpty();
        _rig.Store.Records.Should().Be(0);
    }

    [Fact]
    public async Task GitOpsCommit_AdoptedChartGuardDropped_Refused()
    {
        _rig.Adopt();
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Tenant };
        var deployment = "poc-template/chart/templates/deployment.yaml";
        _rig.Branch.Files[deployment] = _rig.Branch.Files[deployment].Replace("- name: guard", "- name: sidecar", StringComparison.Ordinal);

        var result = await _rig.RunAsync(GuardSeal());

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain(deployment).And.Contain("Adopt chart");
        _rig.Branch.Writes.Should().BeEmpty();
    }

    [Fact]
    public async Task GitOpsCommit_AdoptedTemplateWithoutGuardPlaceholders_Refused()
    {
        _rig.Adopt();
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };
        var app = "poc-template/app/poc.yaml";
        _rig.Branch.Files[app] = _rig.Branch.Files[app].Replace("enabled: {guard_enabled}", "enabled: false", StringComparison.Ordinal);

        var result = await _rig.RunAsync(GuardSeal());

        result.Message.Should().Contain("does not place {guard_enabled}");
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GitOpsCommit_NamedWithoutSealedKey_Refused()
    {
        _rig.Adopt();
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };

        var result = await _rig.RunAsync(PocRenderRig.Seal(secrets: true));

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("POC_GUARD_KEY is not sealed");
    }

    [Fact]
    public async Task GitOpsCommit_NoGuardImageRecorded_Refused()
    {
        _rig.Adopt();
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };
        _rig.Images = PocGuardImages.Given("ghcr.io/codeably-ai/poc-guard", new Dictionary<string, string>(), "1.0.0");

        var result = await _rig.RunAsync(GuardSeal());

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("no guard image is recorded for template version 1.0.0");
    }

    [Fact]
    public async Task GitOpsCommit_NamedOnAdoptedChart_RendersTheGuard_AndRecordsRendered()
    {
        _rig.Adopt();
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };

        var result = await _rig.RunAsync(GuardSeal());

        result.IsSuccess.Should().BeTrue(result.Message);
        var file = _rig.Branch.Files["deploy/shop.yaml"];
        file.Should().Contain("enabled: true").And.Contain("public: false").And.Contain($"poc-guard@{GitOpsCommitRig.GuardDigest}")
            .And.Contain("pocId: \"7\"").And.Contain("dashboardUrl: \"https://codeably.example.internal\"")
            .And.Contain("dataUrl: \"https://codeably.example.internal\"").And.Contain("peer: \"gateway-system\"");
        file.Should().Contain("name: poc-guard").And.Contain("appSecrets: [\"API_KEY\"]");
        _rig.Store.Poc.GuardState.Should().Be(PocGuardStates.Rendered);
    }

    [Fact]
    public async Task GitOpsCommit_AppOnTheGuardPort_Refused()
    {
        _rig.Adopt();
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };
        _rig.Store.Revisions[2] = _rig.Store.Revisions[2] with { Port = PocGuardValues.Port };

        var result = await _rig.RunAsync(GuardSeal());

        result.IsSuccess.Should().BeFalse("an app bound to the guard's port would take the Service from the guard");
        result.Message.Should().Contain($"port {PocGuardValues.Port}, the guard's own port");
        _rig.Branch.Writes.Should().BeEmpty();
    }

    [Fact]
    public async Task GitOpsCommit_PublicOnUnadopted_RendersAsToday()
    {
        var result = await _rig.RunAsync(GuardSeal());

        result.IsSuccess.Should().BeTrue(result.Message);
        _rig.Branch.Files["deploy/shop.yaml"].Should().NotContain("enabled: true");
        _rig.Store.Poc.GuardState.Should().Be(PocGuardStates.None);
    }

    [Fact]
    public async Task GitOpsCommit_NamedStopOnUnadopted_Renders()
    {
        _rig.Store.Poc = _rig.Store.Poc with { SignInMode = PocSignInModes.Named };
        var context = _rig.Context(GuardSeal());
        context.Pipeline.Set(ContextKeys.PocDesiredState, new PocDesiredState(0, 2, PocRenderRig.Digest, null));

        var result = await _rig.Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _rig.Store.Poc.GuardState.Should().Be(PocGuardStates.None);
    }

    /// <summary>A seal holding a secret variable and the guard's key, as SealPocVariables leaves it.</summary>
    internal static PocSealResult GuardSeal() => PocRenderRig.Seal(secrets: true) with
    {
        Files = [new PocSecretFile("poc-secrets.sealed.yaml", PocRenderRig.SealedText), new PocSecretFile("poc-guard.sealed.yaml", GuardText)],
        NeededFiles = ["poc-secrets.sealed.yaml", "poc-guard.sealed.yaml"], HasGuardKey = true, SecretNames = ["API_KEY"],
    };

    private const string GuardText = "apiVersion: bitnami.com/v1alpha1\nkind: SealedSecret\nmetadata:\n  name: poc-guard\n  namespace: poc-shop\n"
        + "spec:\n  encryptedData:\n    \"POC_GUARD_KEY\": AgGuardCipher==\n";
}
