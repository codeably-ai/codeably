using System.ComponentModel;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Tools;

/// <summary>2026-12-07-77d3f: show_changes — the turn's push, mid-turn: what changed in /work/poc goes into the preview and
/// to the PoC's branch now, so the person sees it before the turn ends.</summary>
internal sealed class ShowChangesToolHost(PocBuildTurn turn, PocBuildPublisher publisher) : IToolHost
{
    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? stage, string? investigatorMode)
    {
        _ = stage;
        _ = investigatorMode;
        return [AIFunctionFactory.Create(ShowChanges, name: "show_changes")];
    }

    [Description("Pushes what changed in /work/poc since the last push into the preview and to the PoC's branch now. The turn "
        + "pushes at its end anyway; call this when the person should see a step before you go on. Returns what was pushed or why not.")]
    public Task<string> ShowChanges(CancellationToken ct = default) => publisher.PublishAsync(turn, ct);
}
