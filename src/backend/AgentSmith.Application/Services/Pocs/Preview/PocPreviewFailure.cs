using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: how a preview step fails — a wake leaves the preview <see cref="PocPreviewStates.Failed"/>, so
/// the sleeper puts it to sleep at its next pass and gives its slot back; a failed sleep changes nothing and is tried
/// again.</summary>
public sealed class PocPreviewFailure(IPocPreviewStore store)
{
    public async Task<CommandResult> FailAsync(long pocId, bool wake, string sentence, CancellationToken ct)
    {
        if (wake) await store.RecordAsync(pocId, PocPreviewStates.Failed, null, CancellationToken.None);
        return CommandResult.Fail(sentence);
    }
}
