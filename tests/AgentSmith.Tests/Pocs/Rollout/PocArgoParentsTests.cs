using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-12-10-0bcea: how a follow recognises the target's app-of-apps.</summary>
public sealed class PocArgoParentsTests
{
    [Fact]
    public void Of_TheArgoRepoUrl_AtTheDeployRoot()
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        var target = config.Pocs.Targets[0];
        target.Argo!.RepoUrl = " https://git.example/k8s-poc.git ";
        target.DeployRoot = "";

        var hint = new PocArgoParents(new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())).Of(config, target);

        hint.Should().NotBeNull();
        (hint!.RepoUrls.Single(), hint.Path).Should().Be(("https://git.example/k8s-poc.git", ""));
    }

    [Fact]
    public void Of_NoUrlAtAll_IsNone()
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };

        new PocArgoParents(new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())).Of(config, config.Pocs.Targets[0]).Should().BeNull();
    }

    [Theory]
    [InlineData("https://Git.Example/k8s-poc", ".", true)]
    [InlineData("https://git.example/k8s-poc.git/", "/", true)]
    [InlineData("https://git.example/k8s-poc.git", "deploy", false)]
    [InlineData("https://git.example/other.git", "", false)]
    public void Hint_MatchesTheRepoWithoutDotGit_AndTheRoot(string repoUrl, string path, bool matches) =>
        new ArgoParentHint(["https://git.example/k8s-poc.git"], "").Matches(repoUrl, path).Should().Be(matches);
}
