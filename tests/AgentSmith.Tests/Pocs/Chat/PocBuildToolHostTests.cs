using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Sandbox.Wire;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: the PoC builder's file and shell tools act inside /work/poc of the build sandbox only.</summary>
public sealed class PocBuildToolHostTests
{
    private readonly RecordingBuildSandbox _sandbox = new();

    [Theory]
    [InlineData("../etc/passwd")]
    [InlineData("/etc/passwd")]
    [InlineData("src/../../work/other")]
    [InlineData("")]
    public async Task ReadFile_APathOutsideThePocFolder_IsRefused_AndRunsNothing(string path)
    {
        var said = await Host().ReadFile(path);

        said.Should().StartWith("Error:");
        _sandbox.Steps.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadFile_AnUpload_IsReadUnderWorkUploads()
    {
        await Host().ReadFile("/work/uploads/set-1/data/cities.csv");

        _sandbox.Steps.Should().ContainSingle(s => s.Kind == StepKind.ReadFile && s.Path == "/work/uploads/set-1/data/cities.csv");
    }

    [Theory]
    [InlineData("/work/uploads/../poc/x")]
    [InlineData("/work/uploads/")]
    public async Task ReadFile_AnUploadPathThatLeavesTheUploads_IsRefused(string path)
    {
        (await Host().ReadFile(path)).Should().StartWith("Error:");
        _sandbox.Steps.Should().BeEmpty();
    }

    [Fact]
    public async Task WriteFile_UnderWorkUploads_IsRefused_TheUploadsAreReadOnlyToTheFileTools()
    {
        (await Host().WriteFile("/work/uploads/set-1/x.csv", "x")).Should().StartWith("Error:");
        _sandbox.Steps.Should().BeEmpty();
    }

    [Fact]
    public async Task WriteFile_ARelativePath_WritesUnderThePocFolder()
    {
        await Host().WriteFile("web/src/App.tsx", "export {}");

        _sandbox.Steps.Should().ContainSingle(s => s.Kind == StepKind.WriteFile && s.Path == "/work/poc/web/src/App.tsx");
    }

    [Fact]
    public async Task WriteFile_AnAbsolutePathUnderThePocFolder_IsTaken()
    {
        await Host().WriteFile("/work/poc/api/main.ts", "x");

        _sandbox.Steps.Single().Path.Should().Be("/work/poc/api/main.ts");
    }

    [Fact]
    public async Task EditFile_ATextThatOccursOnce_IsReplaced()
    {
        _sandbox.Answer(s => s.Kind == StepKind.ReadFile, "const a = 1;\nconst b = 2;\n");

        await Host().EditFile("a.ts", "const b = 2;", "const b = 3;");

        _sandbox.Steps.Last().Content.Should().Be("const a = 1;\nconst b = 3;\n");
    }

    [Fact]
    public async Task EditFile_ATextThatOccursTwice_IsRefused()
    {
        _sandbox.Answer(s => s.Kind == StepKind.ReadFile, "x\nx\n");

        (await Host().EditFile("a.ts", "x", "y")).Should().Contain("more than once");
        _sandbox.Steps.Should().ContainSingle();
    }

    [Fact]
    public async Task RunCommand_StartsInThePocFolder()
    {
        await Host().RunCommand("npm test");

        _sandbox.Steps.Single().Args![1].Should().StartWith("mkdir -p /work/poc && cd /work/poc && npm test");
    }

    [Fact]
    public async Task DeleteFile_RemovesTheFileUnderThePocFolder()
    {
        await Host().DeleteFile("old.ts");

        _sandbox.Steps.Single().Args![1].Should().Contain("rm -f -- '/work/poc/old.ts'");
    }

    [Fact]
    public async Task Tools_WithoutABuildSandbox_AnswerWhy()
    {
        var turn = new PocBuildTurn("conv-1", "ann", null) { Refusal = "no dev image for 9.9.9" };

        (await new PocBuildToolHost(turn, null).RunCommand("ls")).Should().Contain("no dev image for 9.9.9");
    }

    [Fact]
    public void GetTools_OffersTheFiveFileAndShellTools()
    {
        Host().GetTools(null, null).Select(t => t.Name).Should()
            .BeEquivalentTo("read_file", "write_file", "edit_file", "delete_file", "run_command");
    }

    private PocBuildToolHost Host()
    {
        var turn = new PocBuildTurn("conv-1", "ann", 7);
        turn.Use(new PocBuildSandbox("key", "conv-1", _sandbox), new NoKeeper());
        return new PocBuildToolHost(turn, null);
    }

    private sealed class NoKeeper : IPocBuildSandboxes
    {
        public Task<(PocBuildSandbox? Sandbox, string? Refusal)> GetOrCreateAsync(
            string conversationId, string templateVersion, AgentSmith.Contracts.Models.Configuration.ResolvedProject project, CancellationToken ct) =>
            Task.FromResult<(PocBuildSandbox?, string?)>((null, "none"));

        public ValueTask KeepAsync(PocBuildSandbox sandbox) => ValueTask.CompletedTask;
    }
}
