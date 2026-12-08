namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-12-08-db59: what <see cref="DashboardDialogOpening"/> decided — route the message on, stop because the answer
/// was already given, or stop and say <see cref="Say"/>.
/// </summary>
public sealed record DialogOpeningOutcome(bool Proceed, ComposedReply? Say = null)
{
    public static DialogOpeningOutcome RouteOn { get; } = new(true);

    public static DialogOpeningOutcome Answered { get; } = new(false);
}
