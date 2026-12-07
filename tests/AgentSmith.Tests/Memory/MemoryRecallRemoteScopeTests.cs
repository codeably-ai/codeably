using AgentSmith.Application.Services.Memory;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Repositories;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Memory;

/// <summary>
/// 2026-12-07-023db: recall reads a design turn's unopened scopes through the host API and opens none of them; an
/// opened scope, a scope at a revision and a run's own sandboxes are read in the sandbox as before; every store is
/// searched at once and one that cannot be read is named while the others answer.
/// </summary>
public sealed class MemoryRecallRemoteScopeTests
{
    private static MemoryEntry Entry(string name, string body) =>
        new(name, $"About {name}", MemoryEntryType.Project, body);

    [Fact]
    public async Task Recall_UnopenedScopes_OpensNoneAndFindsTheRemoteMemory()
    {
        var turn = new RemoteScopeTurn();
        var scopes = new[] { turn.Add("api"), turn.Add("web"), turn.Add("infra") };
        turn.SeedRemote("web", Entry("build-order", "Contracts build before the client."));

        var reply = await turn.Recall().Recall("build order");

        reply.Should().Contain("Contracts build before the client.").And.Contain("repository web");
        turn.Spawner.Spawned.Should().BeEmpty("asking for memories opens no scope");
        scopes.Should().OnlyContain(s => !s.IsMaterialized);
        turn.RemoteCalls.Should().BeEquivalentTo(["list api", "list web", "list infra"]);
    }

    [Fact]
    public async Task Recall_OpenedScope_IsReadInItsSandbox()
    {
        var turn = new RemoteScopeTurn();
        var api = turn.Add("api");
        await api.MaterializeAsync(CancellationToken.None);
        await turn.SeedSandboxAsync("api", Entry("build-order", "Read in the open clone."));

        var reply = await turn.Recall().Recall("build order");

        reply.Should().Contain("Read in the open clone.");
        turn.RemoteCalls.Should().BeEmpty("an open scope answers in its sandbox");
    }

    [Fact]
    public async Task Recall_ScopeAtARevision_IsReadInItsSandbox()
    {
        var turn = new RemoteScopeTurn();
        turn.Add("api", revision: "v2.1.0");
        await turn.SeedSandboxAsync("api", Entry("build-order", "Read at the revision."));

        var reply = await turn.Recall().Recall("build order");

        reply.Should().Contain("Read at the revision.");
        turn.RemoteCalls.Should().BeEmpty("a host read lands on the default branch, not on the scope's revision");
    }

    [Fact]
    public async Task Recall_SearchesEveryStoreAtOnce()
    {
        var turn = new RemoteScopeTurn();
        turn.Add("api");
        turn.Add("web");
        var bothListing = new TaskCompletionSource();
        var started = 0;
        turn.BeforeList = async _ =>
        {
            if (Interlocked.Increment(ref started) == 2) bothListing.SetResult();
            await bothListing.Task.OrHang("both stores listing at once");
        };

        var reply = await turn.Recall().Recall("anything");

        reply.Should().StartWith("No memories matched");
        started.Should().Be(2);
    }

    [Fact]
    public async Task Recall_OneStoreUnreadable_NamesItAndAnswersTheOthers()
    {
        var turn = new RemoteScopeTurn();
        turn.Add("api");
        turn.Add("web");
        turn.SeedRemote("api", Entry("build-order", "Contracts first."));
        turn.BeforeList = name => name == "web" ? throw new HttpRequestException("401 Unauthorized") : Task.CompletedTask;

        var reply = await turn.Recall().Recall("build order");

        reply.Should().Contain("Contracts first.")
            .And.Contain("The memories of repository web could not be read: 401 Unauthorized");
    }

    [Fact]
    public async Task CitationResolver_UnopenedScopes_OpensNone()
    {
        var turn = new RemoteScopeTurn();
        turn.Add("api");
        turn.Add("web");
        turn.SeedRemote("web", Entry("build-order", "Contracts first."));

        var read = await new MemoryCitationResolver(new MemoryRepositoryKey(), turn.Sources())
            .ResolveAsync(turn.Pipeline, turn.Repositories(), RemoteScopeTurn.Root, ["build-order"], default);

        read.Citations.Should().ContainSingle().Which.Repository.Should().Be("web");
        turn.Spawner.Spawned.Should().BeEmpty("a dispute's citation check opens no scope either");
    }

    [Fact]
    public async Task RepositoryStore_RunSandbox_ReadsTheSandboxAndNeverTheHost()
    {
        var run = new RunRepositoriesTestRun();
        var files = run.Add("server", "server");
        await new FileMemoryStore(files, RemoteScopeTurn.Root).UpsertAsync(Entry("build-order", "In the run."), default);
        var providers = new Mock<ISourceProviderFactory>(MockBehavior.Strict);
        var sources = new MemorySources(new NullProjectMemoryRepository(), new MemoryRepositoryKey(), providers.Object);

        var store = sources.RepositoryStore(run.Pipeline, run.Repositories(), RemoteScopeTurn.Root, "server", null);

        (await store!.ListAsync(default)).Should().ContainSingle().Which.Body.Should().Contain("In the run.");
        providers.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task BranchFiles_NoBranch_ReadsTheDefaultBranch()
    {
        var provider = new Mock<ISourceProvider>(MockBehavior.Strict);
        provider.Setup(p => p.TryReadFileAsync("a/x.md", It.IsAny<CancellationToken>())).ReturnsAsync("body");
        provider.Setup(p => p.ListDirectoryAsync("a", It.IsAny<CancellationToken>())).ReturnsAsync(["x.md"]);
        var files = new BranchFiles(provider.Object);

        (await files.TryReadAsync("a/x.md", default)).Should().Be("body");
        (await files.ListAsync("a", 1, default)).Should().Equal("a/x.md");
        provider.Verify(p => p.TryReadFileAsync(It.IsAny<string>(), It.IsAny<BranchName>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
