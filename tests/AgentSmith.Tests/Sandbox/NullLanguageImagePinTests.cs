using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Tests.Browser;
using AgentSmith.Tests.Pocs.Keeper;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Sandbox;

/// <summary>
/// 2026-12-17-3524c, pinned before the image modes: the toolchain image each sandbox built with no language runs in — the
/// PoC git sandbox (fresh, at keep_seconds 0, and the kept pod), the PoC build, browser and dependency-scan sandboxes and the
/// source-scope opener — with and without a project's sandbox.toolchain_image.
/// </summary>
public sealed class NullLanguageImagePinTests
{
    private const string Own = "custom/git:1";
    private static readonly ResolvedProject Plain = new() { Name = "p" };
    private static readonly ResolvedProject WithImage = new() { Name = "p", Sandbox = new SandboxConfig { ToolchainImage = Own } };

    [Theory]
    [InlineData(false, SandboxImageChain.GenericFallbackImage)]
    [InlineData(true, Own)]
    public async Task PocGitSandbox_KeepSecondsZero_Image(bool own, string image)
    {
        var rig = new PocGitKeeperRig();

        await using (await GitSandboxes(rig, 0).OpenAsync(own ? WithImage : Plain, default)) { }

        rig.Specs.Single().ToolchainImage.Should().Be(image);
    }

    [Theory]
    [InlineData(false, SandboxImageChain.GenericFallbackImage)]
    [InlineData(true, Own)]
    public async Task PocGitSandbox_Kept_Image(bool own, string image)
    {
        var rig = new PocGitKeeperRig();

        await using (await GitSandboxes(rig, 7200).OpenAsync(own ? WithImage : Plain, default)) { }

        rig.Specs.Single().ToolchainImage.Should().Be(image, own ? "a project with its own image keeps the fresh path" : "the kept pod runs the generic image");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PocBuildSandboxes_Image_IsTheRecordedDevImage(bool own)
    {
        var rig = new PocGitKeeperRig();
        var sandboxes = new PocBuildSandboxes(rig.Factory, PocGitKeeperRig.SpecBuilder(), rig.Register,
            PocTemplateDevImages.Given("registry.test/poc-template-dev", new Dictionary<string, string> { ["1.2.0"] = "sha256:abc" }),
            Mock.Of<IRunContextAccessor>());

        await sandboxes.GetOrCreateAsync("conv-1", "1.2.0", own ? WithImage : Plain, default);

        rig.Specs.Single().ToolchainImage.Should().Be("registry.test/poc-template-dev@sha256:abc");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BrowserSandboxOpener_Image_IsTheBrowserImage(bool own)
    {
        var fixture = new BrowserRenderFixture();

        await fixture.Opener().OpenAsync(own ? WithImage : Plain, conversationId: null, withoutSecrets: true, default);

        fixture.Specs.Single().ToolchainImage.Should().Be("registry/codeably-sandbox-browser:9.9.9");
    }

    [Theory]
    [InlineData(false, SandboxImageChain.GenericFallbackImage)]
    [InlineData(true, Own)]
    public async Task SourceScopeOpener_Image(bool own, string image)
    {
        var factory = new StubSandboxFactory();
        var opener = new SourceScopeOpener(
            new SourceScopeMaterialiser(new SourceScopeRefresh(), AgentSmith.Tests.TestSupport.TestGitCredentials.Resolver), factory,
            PocGitKeeperRig.SpecBuilder(), Mock.Of<IRunContextAccessor>());

        await opener.SpawnAsync(own ? WithImage : Plain, default);

        factory.Spawned.Single().Spec.ToolchainImage.Should().Be(image);
    }

    private static PocGitSandbox GitSandboxes(PocGitKeeperRig rig, int keepSeconds)
    {
        var config = new AgentSmithConfig { Pocs = new PocsConfig { GitSandbox = new PocGitSandboxConfig { KeepSeconds = keepSeconds } } };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        return new PocGitSandbox(rig.Factory, PocGitKeeperRig.SpecBuilder(), Mock.Of<IRunContextAccessor>(), rig.Keeper, source);
    }
}
