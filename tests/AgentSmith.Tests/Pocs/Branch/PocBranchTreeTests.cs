using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Sandbox.Wire;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a branch folder's tree is held to an upload's bounds before a byte is read, and a link or a
/// submodule is refused as a ZIP's symlink is.</summary>
public sealed class PocBranchTreeTests
{
    private const long Mb = 1024L * 1024;
    private readonly PocBranchTree _tree = new(new PocGit(Mock.Of<IGitTokenResolver>()));

    [Fact]
    public void RefusalOf_PlainAndExecutableFilesWithinBounds_IsNull() =>
        _tree.RefusalOf([File("pocs/a/Dockerfile", 10), new PocBranchEntry("100755", 10, "pocs/a/run.sh")], new PocArchiveLimits()).Should().BeNull();

    [Theory]
    [InlineData("120000", "symbolic link")]
    [InlineData("160000", "submodule")]
    public void RefusalOf_ALinkOrASubmodule_IsRefusedAsKinds(string mode, string said)
    {
        var refusal = _tree.RefusalOf([File("pocs/a/Dockerfile", 10), new PocBranchEntry(mode, -1, "pocs/a/odd")], new PocArchiveLimits());

        refusal!.Check.Should().Be(PocArchiveChecks.Kinds);
        refusal.Reason.Should().Contain("'pocs/a/odd'").And.Contain(said);
    }

    [Fact]
    public void RefusalOf_TooManyFiles_NamesTheKey()
    {
        var refusal = _tree.RefusalOf([File("pocs/a/x", 1), File("pocs/a/y", 1)], new PocArchiveLimits { MaxEntries = 1 });

        (refusal!.Check, refusal.Reason).Should().Match<(string, string)>(r => r.Item1 == PocArchiveChecks.Bounds && r.Item2.Contains(PocArchiveLimits.MaxEntriesKey));
    }

    [Fact]
    public void RefusalOf_ALargeFileOrALargeFolder_NamesTheKey()
    {
        var limits = new PocArchiveLimits { MaxFileMb = 2, MaxUnpackedMb = 3 };

        _tree.RefusalOf([File("pocs/a/big", 3 * Mb)], limits)!.Reason.Should().Contain("'pocs/a/big'").And.Contain(PocArchiveLimits.MaxFileMbKey);
        _tree.RefusalOf([File("pocs/a/x", 2 * Mb), File("pocs/a/y", 2 * Mb)], limits)!.Reason.Should().Contain(PocArchiveLimits.MaxUnpackedMbKey);
    }

    // 2026-12-17-5712 (was 2026-12-09-cfec's credential on the sized listing): the checkout fetches the blobs and carries
    // the repo's credential; the sized listing after it runs locally, so a blob still missing fails instead of fetching alone.
    [Fact]
    public async Task SizedListing_CarriesNoCredential()
    {
        var (sandbox, ran) = Answering("100644 blob abc      12\tpocs/a/Dockerfile\0");

        var entries = await Tree().ListAsync(sandbox, Place, "c0ffee", CancellationToken.None);

        entries.Should().ContainSingle(e => e.Path == "pocs/a/Dockerfile" && e.Size == 12);
        ran.Should().ContainSingle().Which.Should().Match<Step>(s => s.Args!.Contains("-l") && s.Env == null);
    }

    [Fact]
    public async Task SizelessListing_CarriesNoCredential_AndRefusesKindsAndCount()
    {
        var (sandbox, ran) = Answering("100644 blob abc\tpocs/a/Dockerfile\0120000 blob def\tpocs/a/odd\0");

        var refusal = await Tree().ShapeRefusalAsync(sandbox, Place, "c0ffee", new PocArchiveLimits(), CancellationToken.None);
        var counted = await Tree().ShapeRefusalAsync(sandbox, Place, "c0ffee", new PocArchiveLimits { MaxEntries = 1 }, CancellationToken.None);

        (refusal!.Check, counted!.Check).Should().Be((PocArchiveChecks.Kinds, PocArchiveChecks.Kinds));
        refusal.Reason.Should().Contain("'pocs/a/odd'").And.Contain("symbolic link");
        ran.Should().OnlyContain(s => !s.Args!.Contains("-l") && s.Env == null);
    }

    [Fact]
    public async Task SizelessListing_TooManyFiles_NamesTheKey()
    {
        var (sandbox, _) = Answering("100644 blob abc\tpocs/a/x\0100755 blob def\tpocs/a/y\0");

        var refusal = await Tree().ShapeRefusalAsync(sandbox, Place, "c0ffee", new PocArchiveLimits { MaxEntries = 1 }, CancellationToken.None);

        refusal!.Reason.Should().Be($"the folder holds 2 files, more than 1 ({PocArchiveLimits.MaxEntriesKey})");
    }

    [Fact]
    public async Task CheckOut_CarriesTheReposCredential_BecauseItFetchesTheBlobs()
    {
        var (sandbox, ran) = Answering(string.Empty);
        var git = new PocGit(Tokens());

        await new PocBranchCheckout(new PocSparseCheckout(git, Tokens()), git).CheckOutAsync(sandbox, Place, "c0ffee", CancellationToken.None);

        ran.Should().ContainSingle().Which.Should().Match<Step>(s => s.Args!.Contains("checkout") && s.Env!.Values.Contains("pat-123"));
    }

    private static readonly RepoConnection Repo = new() { Name = "poc-src", Type = RepoType.AzureDevOps, Url = "https://dev.azure.com/o/p/_git/r", DefaultBranch = "main" };

    private static readonly PocBranchPlace Place = new("t", Repo, "poc/t/a", "pocs/a", null);

    private static IGitTokenResolver Tokens()
    {
        var tokens = new Mock<IGitTokenResolver>();
        tokens.Setup(t => t.For(Repo)).Returns(new GitCredential("pat-123"));
        return tokens.Object;
    }

    private static PocBranchTree Tree() => new(new PocGit(Tokens()));

    private static (ISandbox Sandbox, List<Step> Ran) Answering(string output)
    {
        var ran = new List<Step>();
        var sandbox = new Mock<ISandbox>();
        sandbox.Setup(s => s.RunStepAsync(It.IsAny<Step>(), null, It.IsAny<CancellationToken>()))
            .Callback<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) => ran.Add(step))
            .ReturnsAsync((Step step, IProgress<StepEvent>? _, CancellationToken _) =>
                new StepResult(StepResult.CurrentSchemaVersion, step.StepId, 0, false, 0, null, output));
        return (sandbox.Object, ran);
    }

    private static PocBranchEntry File(string path, long size) => new("100644", size, path);
}
