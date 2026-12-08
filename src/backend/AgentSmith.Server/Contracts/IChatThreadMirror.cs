namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153b: what a Work it out conversation says, mirrored into the chat thread that shows it. Best effort: a
/// thread that cannot be reached is logged, never thrown, so the dashboard conversation goes on.
/// </summary>
public interface IChatThreadMirror
{
    /// <summary>A line said in the dialog, already in chat markup or a plain string the model wrote.</summary>
    Task TextAsync(string dialogId, string text, CancellationToken ct);

    /// <summary>2026-12-08-c513b: the model's own reply, written in CommonMark; converted to what the thread's platform
    /// renders before it is posted.</summary>
    Task ReplyAsync(string dialogId, string text, CancellationToken ct);

    /// <summary>2026-12-08-c513a: the dialog's turn ended with nothing to say in the thread (cancelled, or an empty
    /// reply); whoever waited there is not waiting any more.</summary>
    Task SettledAsync(string dialogId, CancellationToken ct);

    /// <summary>A person's message stored in the dialog; one written in this thread is not sent back to it.
    /// 2026-12-07-8c7f: <paramref name="sourceVouched"/> says chat's own call (a chat act assertion) named the source;
    /// only then does a source naming this thread keep the message out of it.</summary>
    Task UserTurnAsync(
        string dialogId, string? author, string? source, bool sourceVouched, string text, CancellationToken ct);
}
