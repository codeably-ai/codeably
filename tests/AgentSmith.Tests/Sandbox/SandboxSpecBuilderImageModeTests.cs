using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Tests.Pocs.Keeper;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Tests.Sandbox;

/// <summary>
/// 2026-12-17-3524c: a sandbox whose caller names its image skips the image chain and its warning; a sandbox that wants no
/// language toolchain gets the project's sandbox.toolchain_image, else the generic image, and no missing-toolchain warning.
/// A sandbox that asks for a language and finds none still warns.
/// </summary>
public sealed class SandboxSpecBuilderImageModeTests
{
    private readonly RecordingLoggerProvider _logs = new();

    [Fact]
    public void SandboxSpecBuilder_NamedImage_SkipsTheChainAndItsWarning()
    {
        var spec = PocGitKeeperRig.SpecBuilder(Chain()).Build(Own("custom/git:1"), language: null, pipelineName: null, namedImage: "osv:1");

        spec.ToolchainImage.Should().Be("osv:1", "the caller's image wins over the project's");
        _logs.Entries.Should().BeEmpty();
    }

    [Fact]
    public void SandboxSpecBuilder_NoToolchain_UsesProjectToolchainImage()
    {
        var spec = PocGitKeeperRig.SpecBuilder(Chain()).Build(Own("custom/git:1"), language: null, pipelineName: null, noToolchain: true);

        spec.ToolchainImage.Should().Be("custom/git:1");
        Warnings().Should().BeEmpty();
    }

    [Fact]
    public void SandboxSpecBuilder_NoToolchain_FallsBackWithoutAWarning()
    {
        var spec = PocGitKeeperRig.SpecBuilder(Chain()).Build(new ResolvedProject { Name = "p" }, language: null, pipelineName: null, noToolchain: true);

        spec.ToolchainImage.Should().Be(SandboxImageChain.GenericFallbackImage);
        Warnings().Should().BeEmpty();
    }

    [Fact]
    public void SandboxSpecBuilder_NoLanguageAndNoMode_StillWarns()
    {
        PocGitKeeperRig.SpecBuilder(Chain()).Build(new ResolvedProject { Name = "p" }, language: null, pipelineName: null);

        Warnings().Should().ContainSingle().Which.Should().Contain("No toolchain image is known");
    }

    [Fact]
    public async Task PocGitKeeper_Spawn_LogsNoMissingToolchainWarning()
    {
        var rig = new PocGitKeeperRig(PocGitKeeperRig.SpecBuilder(Chain()));

        await using (await rig.Keeper.LeaseAsync(TimeSpan.FromHours(2), default)) { }

        rig.Specs.Single().ToolchainImage.Should().Be(SandboxImageChain.GenericFallbackImage);
        Warnings().Should().BeEmpty();
    }

    private SandboxImageChain Chain() =>
        new(logger: LoggerFactory.Create(b => b.AddProvider(_logs).SetMinimumLevel(LogLevel.Trace)).CreateLogger<SandboxImageChain>());

    private IEnumerable<string> Warnings() => _logs.Entries.Where(e => e.Level >= LogLevel.Warning).Select(e => e.Message);

    private static ResolvedProject Own(string image) => new() { Name = "p", Sandbox = new SandboxConfig { ToolchainImage = image } };
}
