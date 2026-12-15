using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Sealing;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>2026-12-14-666cd: a wake seals the PoC's own secrets beside the preview's — the preview's names win — hands the
/// commit their names and the variables stamp, and fails naming a PoC secret that cannot be read.</summary>
public sealed class PocPreviewSealHandlerTests
{
    private readonly FakePreviewStore _store = new(PreviewRig.Subject());
    private readonly Mock<IPocVariableValues> _values = new();
    private readonly List<PocSecretOrder> _sealed = [];

    public PocPreviewSealHandlerTests()
    {
        _values.Setup(v => v.ReadPreviewAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(new Dictionary<string, SecretInput>
        {
            [PocPreviewSecretNames.SyncToken] = new("preview-sync-token"), [PocPreviewSecretNames.ViewKey] = new("preview-view-key"),
        }, new Dictionary<string, string>()));
    }

    [Fact]
    public async Task Seal_ThePocsSecrets_BesideThePreviews_ThePreviewsNameWins_AndTheStampIsSet()
    {
        Poc(new() { ["MAPS_API_KEY"] = new("maps-value-1"), [PocPreviewSecretNames.ViewKey] = new("person-view-key") });
        var pipeline = Pipeline();

        var result = await Handler().ExecuteAsync(new PocPreviewSealContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        var secrets = _sealed.Should().ContainSingle().Subject.Entries;
        secrets.Keys.Should().BeEquivalentTo(["MAPS_API_KEY", PocPreviewSecretNames.SyncToken, PocPreviewSecretNames.ViewKey]);
        secrets[PocPreviewSecretNames.ViewKey].Reveal().Should().Be("preview-view-key");
        var variables = pipeline.Get<PocPreviewVariables>(ContextKeys.PocPreviewVariables);
        variables.AppSecrets.Should().Equal("MAPS_API_KEY");
        variables.Stamp.Should().HaveLength(64);
        result.Message.Should().NotContain("maps-value-1");
    }

    [Fact]
    public async Task Seal_AnUnreadablePocSecret_FailsTheWakeNamingIt()
    {
        _values.Setup(v => v.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(
            new Dictionary<string, SecretInput>(), new Dictionary<string, string> { ["MAPS_API_KEY"] = "another master key wraps it" }));
        var pipeline = Pipeline();

        var result = await Handler().ExecuteAsync(new PocPreviewSealContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("MAPS_API_KEY").And.Contain("another master key wraps it");
        _store.Recorded.Should().Equal(PocPreviewStates.Failed);
        _sealed.Should().BeEmpty();
    }

    private void Poc(Dictionary<string, SecretInput> secrets) =>
        _values.Setup(v => v.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(secrets, new Dictionary<string, string>()));

    private PocPreviewSealHandler Handler()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=sealed-secret", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        var config = PreviewRig.Config(c => c.Pocs.Targets[0].Secrets.SealedSecretsCert = cert.ExportCertificatePem());
        var provider = new Mock<IPocSecretProvider>();
        provider.SetupGet(p => p.Name).Returns(config.Current().Targets[0].Secrets.Provider);
        provider.Setup(p => p.Render(It.IsAny<PocSecretOrder>())).Callback<PocSecretOrder>(_sealed.Add).Returns(new PocSecretFile("poc-secrets.yaml", "sealed"));
        provider.Setup(p => p.FileNameOf(It.IsAny<string>())).Returns("poc-secrets.yaml");
        var fingerprint = Mock.Of<IPocSealFingerprint>(f => f.IsAvailable && f.Of(It.IsAny<PocSealInputs>()) == "hmac-sha256:fp");
        IReadOnlyList<PocVariableState> held = [new PocVariableState("MAPS_API_KEY", true, "ann", DateTimeOffset.UnixEpoch, true)];
        var states = Mock.Of<IPocVariableStates>(s => s.ReadAsync(7, It.IsAny<CancellationToken>()) == Task.FromResult(held));
        var run = new PocPreviewRun(_store, config);
        return new PocPreviewSealHandler(run, Secrets(), [provider.Object], new PocSealer(fingerprint), new PocPreviewEnv(), config,
            new PocPreviewFailure(_store), new PocPreviewAppSecrets(_values.Object), new PocVariablesStamp(states));
    }

    private PocPreviewSecrets Secrets()
    {
        var provisioning = new PocDatabaseProvisioning(new PocDatabaseAdmin([], Mock.Of<ISecretValues>()), new PocDatabasePasswordMint(),
            NullLogger<PocDatabaseProvisioning>.Instance);
        return new PocPreviewSecrets(_values.Object, new SecretWrite(Mock.Of<ISecretVault>(),
            Mock.Of<IConfigStore>(s => s.GetSecrets() == new List<AgentSmith.Contracts.Models.ConfigStudio.SecretEntity>())), provisioning);
    }

    private static PipelineContext Pipeline()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PipelineName, PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocId, "7");
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan());
        return pipeline;
    }

    private static ResolvedProject Project() => new() { Name = "poc-ann" };
}
