using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-11-10-ccd9: a line the framework says in a conversation is both kept as a Notice turn and sent,
/// so a reload shows why a card went away — the same pairing a refused filing already uses. It is KEPT FIRST:
/// a send that fails must not take the record with it.
/// </summary>
public sealed class SpecDialogNotices(SpecDialogMessenger messenger, SpecDialogSessionManager sessions)
{
    /// <param name="runId">2026-11-10-d854c: the run of the turn the notice is about, kept on the Notice turn.</param>
    /// <remarks>2026-12-06-d153b: sent as the composed line, so a chat thread showing it reads it in chat markup.</remarks>
    public async Task TellAsync(ConversationState state, ComposedReply notice, CancellationToken ct, string? runId = null)
    {
        ArgumentNullException.ThrowIfNull(notice);
        await KeepAsync(state, notice.In(SpecDialogMarkup.For(state.Platform)), ct, runId);
        await messenger.SendAsync(state.Platform, state.ChannelId, state.ThreadId!, notice, ct);
    }

    /// <summary>A line already in the platform's dialect, kept and then sent.</summary>
    public async Task SayAsync(ConversationState state, string text, CancellationToken ct, string? runId = null)
    {
        await KeepAsync(state, text, ct, runId);
        await messenger.SendAsync(state.Platform, state.ChannelId, state.ThreadId!, text, ct);
    }

    /// <summary>2026-12-08-c513a: a turn that ends without a sent line still ends the wait a chat thread shows.</summary>
    public Task SettledAsync(ConversationState state) =>
        messenger.SettledAsync(state.ChannelId, state.ThreadId!, CancellationToken.None);

    /// <summary>2026-11-10-d854c: keeps the Notice turn without sending it — a cancelled turn's page re-reads it.</summary>
    public Task KeepAsync(ConversationState state, string text, CancellationToken ct, string? runId = null) =>
        sessions.AppendTurnAsync(
            state.Platform, state.ThreadId!, TranscriptRole.Assistant, text, SpecDialogTurnKind.Notice, null, ct, runId: runId);
}
