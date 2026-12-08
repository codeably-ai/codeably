using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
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

    private static PocBranchEntry File(string path, long size) => new("100644", size, path);
}
