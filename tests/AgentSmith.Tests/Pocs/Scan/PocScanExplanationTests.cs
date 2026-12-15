using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Pocs.Scan;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Scan;

/// <summary>2026-11-23-933dc: one call for a blocked verdict over masked findings only — never a raw value or a file
/// body; none for a clean verdict; a failed call leaves no text and says why.</summary>
public sealed class PocScanExplanationTests
{
    private readonly ExplainChats _chats = new();

    [Fact]
    public async Task Explain_ABlockedVerdict_PromptsWithTheMaskedSnippetOnly()
    {
        var verdict = new PocScanVerdict([new PocScanFinding("sec:1", PocScanFindingKinds.Secret, "aws-access-key", "src/config.py", 14,
            "AWS Access Key ID", "critical", "KEY = \"<secret at src/config.py:14>\"", "Remove it", [])], []);

        var explained = await ExplainAsync(verdict);

        (explained.Text, explained.Failure, explained.Omitted).Should().Be((_chats.Answer, null, 0));
        _chats.Prompts.Should().ContainSingle().Which.Should().Contain("<secret at src/config.py:14>").And.Contain("cannot change it")
            .And.NotContain("AKIA");
    }

    [Fact]
    public async Task Explain_ACleanVerdict_MakesNoCall_AFailingCallSaysWhy()
    {
        (await ExplainAsync(new PocScanVerdict([], []))).Should().Be(new PocScanExplained(null, null, 0));
        _chats.Prompts.Should().BeEmpty();

        _chats.Fails = true;
        var blocked = new PocScanVerdict([new PocScanFinding("osv:x", PocScanFindingKinds.Vulnerability, "x", "f", null, "t", "d", null, null, [])], []);
        (await ExplainAsync(blocked)).Failure.Should().Contain("unreachable");
    }

    [Fact]
    public async Task ExplainAsync_ManyFindings_MaskedPromptWithinBudget()
    {
        var findings = Enumerable.Range(1, 5000).Select(i => new PocScanFinding($"sec:{i}", PocScanFindingKinds.Secret, "aws-access-key",
            $"dist/main-{i}.js", 1, "AWS Access Key ID", "critical", "…KEY=\"<secret at dist/main.js:1>\"…", "Remove it", [])).ToList();

        var explained = await ExplainAsync(new PocScanVerdict(findings, []), maxChars: 10_000);

        _chats.Prompts.Should().ContainSingle().Which.Length.Should().BeLessThanOrEqualTo(10_000); // 2026-12-15-1de8a
        _chats.Prompts[0].Should().Contain("pocs.scan.explain_max_chars").And.Contain($"{explained.Omitted} more finding(s)");
        explained.Omitted.Should().BeGreaterThan(4900).And.BeLessThan(5000);
    }

    private Task<PocScanExplained> ExplainAsync(PocScanVerdict verdict, int maxChars = 40_000) =>
        new PocScanExplanation(_chats, new PocScanPrompt(), new SecretMasker(new LoadedSecretValues(new AgentSmithConfig())),
                Mock.Of<IRunContextAccessor>(), NullLogger<PocScanExplanation>.Instance)
            .ExplainAsync("todo", verdict, new AgentConfig { Type = "claude" }, PipelineCostTracker.GetOrCreate(new PipelineContext()), maxChars, default);
}
