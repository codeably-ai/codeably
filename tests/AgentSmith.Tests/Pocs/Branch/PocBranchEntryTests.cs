using AgentSmith.Application.Services.Pocs.Branch;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-07-77d3c: only git's plain and executable file modes are files.</summary>
public sealed class PocBranchEntryTests
{
    [Theory]
    [InlineData("100644", true)]
    [InlineData("100755", true)]
    [InlineData("120000", false)]
    [InlineData("160000", false)]
    public void IsFile_ByMode(string mode, bool file) => new PocBranchEntry(mode, 1, "p").IsFile.Should().Be(file);
}
