using AgentSmith.Application.Models;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Scan;

/// <summary>
/// 2026-11-23-933dc: one call with the poc- project's agent, for a BLOCKED verdict only, over the masked findings (the
/// prompt passes through the run's secret masker as well). The answer is untrusted text stored beside the verdict; no
/// rule reads it. A failed call leaves no explanation and names why; the verdict stands.
/// 2026-12-15-1de8a: the prompt is masked per finding and held to <c>maxChars</c> (pocs.scan.explain_max_chars);
/// how many findings it left out is answered with the text.
/// </summary>
public sealed class PocScanExplanation(
    IChatClientFactory chats, PocScanPrompt prompts, SecretMasker masker, IRunContextAccessor runContext,
    ILogger<PocScanExplanation> logger)
{
    public const string RoleName = "poc-scan-explainer";

    public async Task<PocScanExplained> ExplainAsync(
        string pocName, PocScanVerdict verdict, AgentConfig agent, PipelineCostTracker costs, int maxChars, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(verdict);
        ArgumentNullException.ThrowIfNull(costs);
        if (!verdict.IsBlocked) return new(null, null, 0);
        var prompt = prompts.For(pocName, verdict, maxChars, text => masker.Apply(text, SecretMasker.ProviderPlaceholder));
        try
        {
            var chat = chats.Create(agent, ModelRoleUses.PocScanExplanation.Role);
            using var _ = costs.BeginCall(RoleName, RoleName, SkillExecutionPhase.Verify, RoleName);
            using var _scope = runContext.BeginCallScope(RoleName, SkillExecutionPhase.Verify.ToString(), RoleName);
            var response = await chat.GetResponseAsync(
                [new ChatMessage(ChatRole.User, prompt.Text)],
                new ChatOptions { MaxOutputTokens = chats.GetMaxOutputTokens(agent, ModelRoleUses.PocScanExplanation.Role) }, ct);
            costs.Track(response);
            return new(response.Text, null, prompt.Omitted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The PoC scan explanation failed; the verdict stands without one");
            return new(null, ex.Message, prompt.Omitted);
        }
    }
}

/// <summary>2026-12-15-1de8a: the explanation, why there is none, and how many findings the prompt left out.</summary>
public sealed record PocScanExplained(string? Text, string? Failure, int Omitted);
