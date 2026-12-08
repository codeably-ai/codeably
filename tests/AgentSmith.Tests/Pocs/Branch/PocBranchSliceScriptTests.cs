using AgentSmith.Application.Services.Pocs.Branch;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-07-77d3c: path, offset and length travel as positional arguments to 'sh -c', never inside the script.</summary>
public sealed class PocBranchSliceScriptTests
{
    [Fact]
    public void For_TwoSlices_PassesEachAsThreeArguments_AfterTheScript()
    {
        var step = new PocBranchSliceScript().For([new PocBranchSlice("pocs/a/x'y", 0, 4), new PocBranchSlice("pocs/a/z", 12, 3)]);

        step.Command.Should().Be("sh");
        step.Args![0].Should().Be("-c");
        step.Args[1].Should().NotContain("pocs/a");
        step.Args.Skip(2).Should().Equal("sh", "pocs/a/x'y", "0", "4", "pocs/a/z", "12", "3");
    }
}
