using AgentSmith.Application.Models;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Scans.Probes;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-5c2e: a scan with a live target tells its master, as facts of this run, where the target is, who
/// it can act as, whether it may write and how many requests are left.</summary>
public sealed class LiveTargetPromptSectionTests
{
    private const string TokenA = "token-of-persona-a";

    [Fact]
    public void Render_WithPersonasAndProbesSent_StatesTargetPersonasReadOnlyAndRequestsLeft()
    {
        var pipeline = ApiProbeDoubles.Pipeline(new ApiScanConfig { MaxProbeRequests = 200 },
            sessions: new Dictionary<string, string> { ["b"] = "token-of-persona-b", ["a"] = TokenA });
        pipeline.Set(ContextKeys.HttpProbeResults, Enumerable.Range(0, 29)
            .Select(i => new HttpProbeResult("anonymous", "GET", $"{ApiProbeDoubles.Target}/x/{i}", 401,
                new Dictionary<string, string>(), "", 1)).ToList());

        var section = LiveTargetPromptSection.Render(pipeline);

        section.Should().Contain("## This run").And.Contain(ApiProbeDoubles.Target)
            .And.Contain("a, b, each signed in").And.Contain("not allowed")
            .And.Contain("171 of 200 left").And.Contain("29 already sent");
        section.Should().NotContain(TokenA).And.NotContain("token-of-persona-b");
    }

    [Fact]
    public void Render_WithoutPersonas_SaysRequestsGoAnonymously()
    {
        var section = LiveTargetPromptSection.Render(ApiProbeDoubles.Pipeline(allowWrites: true));

        section.Should().Contain("none signed in").And.Contain("anonymously")
            .And.Contain("**Writes:** allowed").And.Contain("200 of 200 left.");
    }

    [Fact]
    public void Render_WithoutTarget_IsEmpty() =>
        LiveTargetPromptSection.Render(new PipelineContext()).Should().BeEmpty();

    [Fact]
    public void SentCount_ReadsWithoutCreatingTheRecord()
    {
        var pipeline = new PipelineContext();

        ApiProbe.SentCount(pipeline).Should().Be(0);
        pipeline.TryGet<List<HttpProbeResult>>(ContextKeys.HttpProbeResults, out _).Should().BeFalse();
    }

    [Fact]
    public void ScanMasterPrompt_OfARunWithATarget_CarriesTheSection()
    {
        var prompt = new ScanMasterPromptFactory().Build(ApiProbeDoubles.Pipeline(),
            new Repository(new BranchName("main"), "https://example.test/repo.git"), ["repo"]);

        prompt.Should().Contain("## This run");
    }
}
