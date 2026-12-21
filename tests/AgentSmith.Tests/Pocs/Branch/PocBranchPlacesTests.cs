using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.Preview;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-20-7534j: a ticket branch preview reads its project's repository, not the target's source repo, at the
/// repository's root when its folder is empty.</summary>
public sealed class PocBranchPlacesTests
{
    private static readonly RepoConnection ProjectRepo = new() { Name = "web-src", Url = "https://git.example/web-src.git" };

    [Fact]
    public async Task ProjectRepo_Read()
    {
        var asked = new List<string>();
        var host = new Mock<ISourceProvider>();
        host.As<IBranchHeadReader>().Setup(h => h.GetBranchHeadAsync(It.IsAny<BranchName>(), It.IsAny<CancellationToken>())).ReturnsAsync("head-1");
        var sources = new Mock<ISourceProviderFactory>();
        sources.Setup(s => s.Create(It.IsAny<RepoConnection>())).Callback<RepoConnection>(r => asked.Add(r.Name)).Returns(host.Object);

        var head = await new PocBranchHead(Places(), sources.Object, NullLogger<PocBranchHead>.Instance)
            .ReadAsync("main", "codeably/42", string.Empty, default, ProjectRepo);

        head.Should().Be((true, "head-1"));
        asked.Should().Equal("web-src");
    }

    [Fact]
    public void Resolve_AGivenRepo_IsTheRepo_WithNoPipelineFile_AndTheRootFolder()
    {
        var (place, problem) = Places().Resolve("main", "codeably/42", string.Empty, ProjectRepo);

        problem.Should().BeNull();
        (place!.Repo, place.PipelinePath, place.PathSpec, place.SparsePattern).Should().Be((ProjectRepo, (string?)null, ".", "/*"));
    }

    [Fact]
    public void Resolve_AFolder_IsItsPathSpecAndSparsePattern()
    {
        var (place, _) = Places().Resolve("main", "codeably/42", "apps/web/", ProjectRepo);

        (place!.PathSpec, place.SparsePattern).Should().Be(("apps/web/", "/apps/web/"));
    }

    private static PocBranchPlaces Places() => new(PreviewRig.Config(), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()));
}
