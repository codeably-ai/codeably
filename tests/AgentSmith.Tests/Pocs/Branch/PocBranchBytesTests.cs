using AgentSmith.Application.Services.Pocs.Branch;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Branch;

/// <summary>2026-12-07-77d3c: the read is planned from the tree's sizes — small files share a step, a large one is sliced,
/// and no step's raw bytes pass the budget that keeps its base64 under the sandbox's capture cap.</summary>
public sealed class PocBranchBytesTests
{
    [Fact]
    public void Plan_SmallFiles_ShareOneStep_AndAnEmptyFileIsOneEmptySlice()
    {
        var steps = PocBranchBytes.Plan([File("a", 10), File("b", 0), File("c", 20)]);

        steps.Should().ContainSingle().Which.Select(s => (s.Path, s.Offset, s.Length)).Should().Equal(("a", 0L, 10L), ("b", 0L, 0L), ("c", 0L, 20L));
    }

    [Fact]
    public void Plan_ALargeFile_IsSlicedAcrossSteps_WithinTheBudget()
    {
        var budget = PocBranchSliceScript.RawBudget;

        var steps = PocBranchBytes.Plan([File("big", budget * 2 + 5), File("small", 3)]);

        steps.Should().HaveCount(3);
        steps.Should().OnlyContain(step => step.Sum(s => s.Length) <= budget);
        steps.SelectMany(s => s).Where(s => s.Path == "big").Select(s => s.Offset).Should().Equal(0, budget, budget * 2);
        steps[^1].Select(s => s.Path).Should().Equal("big", "small");
    }

    [Fact]
    public void Plan_ManySmallFiles_StartANewStepAfterMaxSlices()
    {
        var steps = PocBranchBytes.Plan([.. Enumerable.Range(0, PocBranchSliceScript.MaxSlices + 1).Select(i => File($"f{i}", 1))]);

        steps.Select(s => s.Count).Should().Equal(PocBranchSliceScript.MaxSlices, 1);
    }

    private static PocBranchEntry File(string path, long size) => new("100644", size, path);
}
