using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Application.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-10-0bcec: the PoC builder's prompt names the person's uploads with their paths, so the agent knows them
/// whether or not its model sees images.</summary>
public sealed class PocBuildPromptFactoryTests
{
    [Fact]
    public void Uploads_NameEachUploadWithItsPath_ImagesAndFilesAlike()
    {
        var turn = new PocBuildTurn("conv-1", "ann-person", 7)
        {
            Uploads =
            [
                new PocBuildUpload("/work/uploads/img-1", true, ["image.png"]),
                new PocBuildUpload("/work/uploads/set-1", false, ["data/cities.csv", "notes.md"]),
            ],
        };

        var said = PocBuildPromptFactory.Uploads(turn);

        said.Should().Contain("## Uploads").And.Contain("/work/uploads/img-1/image.png")
            .And.Contain("/work/uploads/set-1/ (files the person attached): data/cities.csv, notes.md").And.Contain("read_file");
    }

    [Fact]
    public void Uploads_AnUploadThatWasNotCopied_SaysWhy()
    {
        var turn = new PocBuildTurn("conv-1", "ann-person", 7) { Uploads = [new PocBuildUpload("/work/uploads/set-1", false, [], "gone")] };

        PocBuildPromptFactory.Uploads(turn).Should().Contain("could not be copied — gone");
    }

    [Fact]
    public void Uploads_None_AddNothing() =>
        PocBuildPromptFactory.Uploads(new PocBuildTurn("conv-1", "ann-person", 7)).Should().BeEmpty();

    // 2026-12-10-0bceb: the repair pass carries the red check's output; an ordinary turn carries none.
    [Fact]
    public void Repair_OnTheRepairPass_CarriesTheChecksOutput_AndNotOtherwise()
    {
        var pipeline = new PipelineContext();
        PocBuildPromptFactory.Repair(pipeline).Should().BeEmpty();

        pipeline.Set(ContextKeys.PocBuildCheckRed, "web/src/App.tsx(3,7): error TS2322");

        PocBuildPromptFactory.Repair(pipeline).Should().Contain("## Fix the check").And.Contain("error TS2322").And.Contain("npm run check");
    }

    // 2026-12-14-666cd: the PoC's variables by name and kind, never a value; request_variable is the way to ask for one.
    [Fact]
    public void Variables_ListedByNameAndKind_NeverAValue()
    {
        var turn = new PocBuildTurn("conv-1", "ann-person", 7)
        {
            Variables =
            [
                new AgentSmith.Contracts.Pocs.PocVariableState("MAPS_API_KEY", true, "ann", DateTimeOffset.UnixEpoch, true),
                new AgentSmith.Contracts.Pocs.PocVariableState("LOG_LEVEL", false, "ann", DateTimeOffset.UnixEpoch, true),
            ],
        };

        var said = PocBuildPromptFactory.Variables(turn);

        said.Should().Contain("## Variables").And.Contain("- MAPS_API_KEY (secret)").And.Contain("- LOG_LEVEL (plain)")
            .And.Contain("request_variable");
        PocBuildPromptFactory.Variables(new PocBuildTurn("conv-1", "ann-person", null)).Should().BeEmpty("there is no PoC yet");
    }

    // 2026-12-14-666cc: the sketch Build it like this accepted, by key and version, with read_mock to read it.
    [Fact]
    public void Sketch_Accepted_NamesKeyAndVersionUnderSketchToBuildFrom_NoneWithout()
    {
        var turn = new PocBuildTurn("conv-1", "ann-person", 7) { Sketch = new PocBuildSketch("start-page", 2) };

        PocBuildSketchSection.Render(turn).Should().Contain("## Sketch to build from").And.Contain("start-page v2")
            .And.Contain("read_mock").And.NotContain("template");
        PocBuildSketchSection.Render(new PocBuildTurn("conv-1", "ann-person", 7)).Should().BeEmpty();
    }
}
