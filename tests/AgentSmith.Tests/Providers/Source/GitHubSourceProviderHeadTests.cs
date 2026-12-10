using AgentSmith.Infrastructure.Models;
using AgentSmith.Contracts.Providers;
using AgentSmith.Infrastructure.Services.Providers.Source;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Octokit;

namespace AgentSmith.Tests.Providers.Source;

/// <summary>GitHub's issue_comment carries no head, so a command's pull request is read for it.</summary>
public sealed class GitHubSourceProviderHeadTests
{
    private const string Token = "ghp-test";
    private readonly Mock<IPullRequestsClient> _pullRequests = new();
    private readonly Mock<IReferencesClient> _references = new();

    [Theory]
    [InlineData("example/sample-app", true)]
    [InlineData("stranger/sample-app", false)]
    public async Task HeadAsync_ReadsBranchForkAndUrl(string headRepo, bool same)
    {
        _pullRequests.Setup(c => c.Get("example", "sample-app", 42)).ReturnsAsync(Pr(headRepo));

        var head = await ((IPullRequestHeadReader)CreateSut()).HeadAsync("42", CancellationToken.None);

        head.Should().Be(new PullRequestHead("agent-smith/42", same, "https://github.com/example/sample-app/pull/42"));
    }

    // 2026-12-10-0bcea: a branch's head is its ref's object sha; none for a branch the host does not know.
    [Fact]
    public async Task BranchHead_IsTheRefsSha_AndNullWhenNotFound()
    {
        var reference = new Reference();
        var tagged = new TagObject();
        Set(tagged, nameof(TagObject.Sha), "c0ffee");
        Set(reference, nameof(Reference.Object), tagged);
        _references.Setup(r => r.Get("example", "sample-app", "heads/poc/main/shop")).ReturnsAsync(reference);
        _references.Setup(r => r.Get("example", "sample-app", "heads/gone"))
            .ThrowsAsync(new NotFoundException("gone", System.Net.HttpStatusCode.NotFound));
        var sut = (IBranchHeadReader)CreateSut();

        (await sut.GetBranchHeadAsync(new AgentSmith.Domain.Models.BranchName("poc/main/shop"), CancellationToken.None)).Should().Be("c0ffee");
        (await sut.GetBranchHeadAsync(new AgentSmith.Domain.Models.BranchName("gone"), CancellationToken.None)).Should().BeNull();
    }

    private static PullRequest Pr(string headRepo)
    {
        var repository = new Octokit.Repository();
        Set(repository, nameof(Octokit.Repository.FullName), headRepo);
        var head = new GitReference();
        Set(head, nameof(GitReference.Ref), "agent-smith/42");
        Set(head, nameof(GitReference.Repository), repository);
        var pr = new PullRequest(42);
        Set(pr, nameof(PullRequest.Head), head);
        Set(pr, nameof(PullRequest.HtmlUrl), "https://github.com/example/sample-app/pull/42");
        return pr;
    }

    // Octokit's response models have protected setters; the provider only reads them.
    private static void Set(object target, string property, object value) =>
        target.GetType().GetProperty(property)!.GetSetMethod(nonPublic: true)!.Invoke(target, [value]);

    private ISourceProvider CreateSut()
    {
        var client = new Mock<IGitHubClient>();
        client.SetupGet(c => c.PullRequest).Returns(_pullRequests.Object);
        var git = new Mock<IGitDatabaseClient>();
        git.SetupGet(g => g.Reference).Returns(_references.Object);
        client.SetupGet(c => c.Git).Returns(git.Object);
        var factory = new Mock<IGitHubClientFactory>();
        factory.Setup(f => f.Create(It.IsAny<GitHubRepoAddress>(), Token)).Returns(client.Object);
        return new GitHubSourceProvider(new GitHubSourceConnection("https://github.com/example/sample-app", Token, "main"),
            factory.Object, NullLogger<GitHubSourceProvider>.Instance);
    }
}
