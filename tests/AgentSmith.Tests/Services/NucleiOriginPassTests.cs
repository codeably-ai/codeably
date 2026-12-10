using AgentSmith.Application.Services;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Providers;
using AgentSmith.Infrastructure.Services.Nuclei;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Services;

/// <summary>2026-12-10-0e50a: same-host redirects, a pass of origin templates against the target alone,
/// and every finding's tags handed to the master.</summary>
public sealed class NucleiOriginPassTests
{
    [Fact]
    public void Arguments_FollowRedirectsOnTheSameHostOnly()
    {
        var args = NucleiArgumentBuilder.BuildArguments(new NucleiConfig());

        args.Should().Contain("-follow-host-redirects");
        args.Should().NotContain("-follow-redirects");
    }

    [Fact]
    public void Config_DefaultsCarryTheOriginTags() =>
        new NucleiConfig().OriginTags.Should().Be("exposure,misconfig,config");

    [Fact]
    public async Task Scan_WithOriginTags_RunsASecondPassAgainstTheTargetAlone()
    {
        var requests = new List<ToolRunRequest>();
        var runner = new Mock<IToolRunner>();
        runner.Setup(r => r.RunAsync(It.IsAny<ToolRunRequest>(), It.IsAny<CancellationToken>()))
            .Callback<ToolRunRequest, CancellationToken>((r, _) => requests.Add(r))
            .ReturnsAsync((ToolRunRequest r, CancellationToken _) => new ToolResult(
                "", "", r.Arguments.Contains("exposure,misconfig,config")
                    ? """{"template-id":"git-config","info":{"name":"Git Config","severity":"medium","tags":["exposure","config"]},"matched-at":"https://api.example.com/.git/config"}"""
                    : "",
                0, 3));
        var swagger = Path.GetTempFileName();
        File.WriteAllText(swagger, """{"paths":{"/users":{}}}""");
        try
        {
            var spawner = new NucleiSpawner(runner.Object, new NucleiConfig(), new ToolRunnerConfig(),
                NullLogger<NucleiSpawner>.Instance);

            var result = await spawner.ScanAsync("https://api.example.com", swagger, CancellationToken.None);

            requests.Should().HaveCount(2);
            requests[0].InputFiles!["targets.txt"].Should().Contain("https://api.example.com/users");
            requests[0].Arguments.Should().Contain("api,auth,token,cors,ssl");
            requests[1].InputFiles!["targets.txt"].Should().Be("https://api.example.com");
            requests[1].Arguments.Should().Contain("exposure,misconfig,config");
            result.Findings.Should().ContainSingle().Which.Tags.Should().Equal("exposure", "config");
            result.DurationSeconds.Should().Be(6);
            result.Degraded.Should().BeFalse();
        }
        finally { File.Delete(swagger); }
    }

    [Fact]
    public async Task Scan_WithoutOriginTags_RunsOnePass()
    {
        var runner = new Mock<IToolRunner>();
        runner.Setup(r => r.RunAsync(It.IsAny<ToolRunRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ToolResult("", "", "", 0, 1));
        var swagger = Path.GetTempFileName();
        File.WriteAllText(swagger, "{}");
        try
        {
            var spawner = new NucleiSpawner(runner.Object, new NucleiConfig { OriginTags = "" }, new ToolRunnerConfig(),
                NullLogger<NucleiSpawner>.Instance);

            await spawner.ScanAsync("https://api.example.com", swagger, CancellationToken.None);

            runner.Verify(r => r.RunAsync(It.IsAny<ToolRunRequest>(), It.IsAny<CancellationToken>()), Times.Once);
        }
        finally { File.Delete(swagger); }
    }

    [Fact]
    public void Merge_NamesTheOriginPassInItsDegradation()
    {
        var merged = NucleiScanOutcome.Merge(
            new NucleiResult([], 5, "a"),
            new NucleiResult([], 7, "b", Degraded: true, DegradedReason: "cut off at its 180s time limit before it finished"));

        merged.Degraded.Should().BeTrue();
        merged.DegradedReason.Should().Be("origin pass cut off at its 180s time limit before it finished");
        merged.DurationSeconds.Should().Be(12);
    }

    [Theory]
    [InlineData("""{"template-id":"t","info":{"name":"n","severity":"low","tags":["exposure","config"]},"matched-at":"u"}""")]
    [InlineData("""{"template-id":"t","info":{"name":"n","severity":"low","tags":"exposure, config"},"matched-at":"u"}""")]
    public void Reader_KeepsTheTemplatesTags(string line) =>
        NucleiFindingReader.ParseJsonLines(line).Single().Tags.Should().Equal("exposure", "config");

    [Fact]
    public void MasterSummary_ListsEachTemplateWithWhereAndTags()
    {
        var nuclei = new NucleiResult(
        [
            new NucleiFinding("git-config", "Git Config", "medium", "https://h/.git/config", null, null, Tags: ["exposure", "config"]),
            new NucleiFinding("tech-detect", "Tech", "info", "https://h/a", null, null),
            new NucleiFinding("tech-detect", "Tech", "info", "https://h/b", null, null),
        ], 1, "");

        var text = ApiScanFindingsCompressor.BuildSummary(nuclei, spectral: null, zap: null);

        text.Should().Contain("### Nuclei (3 findings)");
        text.Should().Contain("- [MEDIUM] git-config: Git Config — https://h/.git/config (tags: exposure, config)");
        text.Should().Contain("- [INFO] tech-detect: Tech — 2 matches, first https://h/a");
        text.IndexOf("git-config", StringComparison.Ordinal)
            .Should().BeLessThan(text.IndexOf("tech-detect", StringComparison.Ordinal), "higher severity first");
    }
}
