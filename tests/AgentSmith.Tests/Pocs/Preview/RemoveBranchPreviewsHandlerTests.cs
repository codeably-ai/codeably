using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Removal;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Specs;
using AgentSmith.Contracts.Tickets;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.GitOps;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-21-5fc2: the branch-cleanup run's second step removes a ticket branch preview whose ticket was closed or whose
/// branch is gone — its file, its own secret values, then its row; a preview run holding its gate, or a secret that cannot
/// be deleted, keeps the row for the next pass; PoC previews are never among the rows it reads.
/// </summary>
public sealed class RemoveBranchPreviewsHandlerTests
{
    private static readonly BranchPreview Closed = new(new PreviewId(71), "42", "codeably/42", "web-src", "web-42", "main");
    private static readonly BranchPreview Open = new(new PreviewId(72), "43", "codeably/43", "web-src", "web-43", "main");

    private readonly FakePreviewStore _store = new();
    private readonly FakeGitOpsBranch _gitops = new();
    private readonly Mock<ISecretVault> _vault = new();
    private readonly Mock<ITicketClosedMarkStore> _marks = new();
    private readonly List<string> _branches = ["codeably/42", "codeably/43"];

    public RemoveBranchPreviewsHandlerTests()
    {
        _store.Branches.AddRange([Closed, Open]);
        _vault.Setup(v => v.StatesAsync(It.IsAny<SecretScope>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _vault.Setup(v => v.DeleteAsync(It.IsAny<SecretScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        CloseTickets();
        foreach (var key in new[] { "web-42", "web-43" })
            _gitops.Files[PocsConfigTests.Sound().Targets[0].DeployFile(PocPreviewNames.File(key))] = new PocPreviewFile().Header(key) + "\nkind: Application\n";
    }

    [Fact]
    public async Task ClosedTicket_FileSecretsRowRemoved()
    {
        CloseTickets("42");
        _vault.Setup(v => v.StatesAsync(SecretScope.Preview(71), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StoredSecretState(PocPreviewSecretNames.ViewKey, "poc-preview", DateTimeOffset.UtcNow, "k1", true, true)]);

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("ticket 42").And.Contain("closed");
        _store.Deleted.Should().Equal(new PreviewId(71));
        _gitops.Files.Keys.Should().NotContain(k => k.Contains("web-42")).And.Contain(k => k.Contains("web-43"));
        _vault.Verify(v => v.DeleteAsync(SecretScope.Preview(71), PocPreviewSecretNames.ViewKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BranchGone_Removed()
    {
        _branches.Remove("codeably/43");

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("codeably/43 is gone");
        _store.Deleted.Should().Equal(new PreviewId(72));
    }

    [Fact]
    public async Task GateHeld_RowKept()
    {
        CloseTickets("42");
        _store.PreviewRunHeldBy = "wake-9";

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue("a held preview waits for the next pass");
        result.Message.Should().Contain("wake-9").And.Contain("next pass");
        _store.Deleted.Should().BeEmpty();
        _gitops.Files.Keys.Should().Contain(k => k.Contains("web-42"));
    }

    [Fact]
    public async Task SecretDeleteFails_RowKept()
    {
        CloseTickets("42");
        _vault.Setup(v => v.StatesAsync(SecretScope.Preview(71), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StoredSecretState(PocPreviewSecretNames.ViewKey, "poc-preview", DateTimeOffset.UtcNow, "k1", true, true)]);
        _vault.SetupGet(v => v.Unavailable).Returns("no master key");

        var result = await RunAsync();

        result.IsSuccess.Should().BeFalse("the only removal it tried failed");
        result.Message.Should().Contain("cannot be deleted");
        _store.Deleted.Should().BeEmpty();
    }

    [Fact]
    public async Task PocPreview_Untouched()
    {
        _store.Branches.Clear();
        CloseTickets("42");

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Be("No ticket preview in this project.");
        _store.Deleted.Should().BeEmpty();
        _store.Forgotten.Should().Be(0);
        _gitops.Writes.Should().BeEmpty();
    }

    [Fact]
    public void BranchCleanup_RemovesPreviewsAfterTheSweep() =>
        PipelinePresets.BranchCleanup.Should().EndWith([CommandNames.CleanupWorkBranches, CommandNames.RemoveBranchPreviews]);

    private void CloseTickets(params string[] tickets) =>
        _marks.Setup(m => m.OfAsync("issues", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([.. tickets.Select(t => new TicketClosedMark("issues", TicketKey.For("github", t).Value, t, "web", DateTimeOffset.UtcNow, "ann", null, [], false))]);

    private Task<CommandResult> RunAsync()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.RunId, "cleanup-1");
        var project = new ResolvedProject
        {
            Name = "web", Tracker = new TrackerConnection { Name = "issues", Type = TrackerType.GitHub }, Repos = [new RepoConnection { Name = "web-src" }],
        };
        return Handler().ExecuteAsync(new RemoveBranchPreviewsContext(project, pipeline), default);
    }

    private RemoveBranchPreviewsHandler Handler()
    {
        var host = new Mock<ISourceProvider>();
        host.As<IWorkBranchCleanup>().Setup(h => h.ListWorkBranchesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => [.. _branches.Select(b => new WorkBranchTip(b, "sha"))]);
        var sources = Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == host.Object);
        var config = PreviewRig.Config(c => c.Repos[c.Pocs.Targets[0].SourceRepo] = new RepoConnection { Name = "poc-src", Url = "https://git.example/poc-src.git" });
        var files = new PocPreviewRemoval(new PocPreviewRun(_store, config), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), config,
            _gitops, new PocPreviewFile(), _store);
        var secrets = new PocSecretRemoval(_vault.Object, new SecretWrite(_vault.Object, Mock.Of<IConfigStore>()));
        var removal = new BranchPreviewRemoval(_store, files, secrets, config, NullLogger<BranchPreviewRemoval>.Instance);
        return new RemoveBranchPreviewsHandler(_store, _marks.Object, sources, removal, NullLogger<RemoveBranchPreviewsHandler>.Instance);
    }
}
