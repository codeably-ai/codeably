namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153b: what a Work it out conversation says, mirrored into the chat thread that shows it. Best effort: a
/// thread that cannot be reached is logged, never thrown, so the dashboard conversation goes on.
/// </summary>
public interface IChatThreadMirror
{
    /// <summary>A line said in the dialog, already in chat markup or a plain string the model wrote.</summary>
    Task TextAsync(string dialogId, string text, CancellationToken ct);

    /// <summary>A person's message stored in the dialog; one written in this thread is not sent back to it.
    /// 2026-12-07-8c7f: <paramref name="originVouched"/> says chat's own call (a chat act assertion) named the origin;
    /// only then does an origin naming this thread keep the message out of it.</summary>
    Task UserTurnAsync(
        string dialogId, string? author, string? origin, bool originVouched, string text, CancellationToken ct);
}
