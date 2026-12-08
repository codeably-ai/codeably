using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Publish;

/// <summary>2026-12-07-77d3c: poc-publish is poc-deploy without the source commit — the commit exists on the PoC's branch
/// already — and the revision's source picks the run; the starter's Argo keys default to argocd and the GitOps clone.</summary>
public sealed class PocPublishPresetTests
{
    [Fact]
    public void PocPublish_IsPocDeployWithoutTheSourceCommit_AndIsResolvable()
    {
        PipelinePresets.PocPublish.Should().Equal(PipelinePresets.PocDeploy.Where(c => c != CommandNames.PocSourceCommit));
        PipelinePresets.TryResolve(PipelinePresets.PocPublishName).Should().Equal(PipelinePresets.PocPublish);
        PocPresets.Names.Should().Contain(PipelinePresets.PocPublishName);
    }

    [Theory]
    [InlineData(PocRevisionSources.Branch, PipelinePresets.PocPublishName)]
    [InlineData(PocRevisionSources.Upload, PipelinePresets.PocDeployName)]
    [InlineData(null, PipelinePresets.PocDeployName)]
    public void PipelineOf_FollowsTheRevisionsSource(string? source, string pipeline) =>
        PocRunGate.PipelineOf(new PocRevision { Source = source }).Should().Be(pipeline);

    [Theory]
    [InlineData("branch", true)]
    [InlineData("upload", false)]
    [InlineData(null, false)]
    public void IsBranch_OnlyForBranch(string? source, bool branch) => PocRevisionSources.IsBranch(source).Should().Be(branch);

    [Fact]
    public void PocArgoConfig_Defaults_AreArgocdAndNoRepoUrl() =>
        (new PocArgoConfig().Namespace, new PocArgoConfig().RepoUrl).Should().Be(("argocd", ""));
}
