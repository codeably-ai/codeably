namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: what a render puts into the guarded chart's guard values — whether the guard is on (only on codeably's
/// adopted chart with the PoC's key sealed), whether it passes everyone (a public PoC), its image by digest, the PoC's id,
/// codeably's sign-in address and the data layer's address the app calls. <see cref="Off"/> renders the chart as before.
/// </summary>
public sealed record PocGuardValues(bool Enabled, bool Public, string Image, long PocId, string DashboardUrl, string DataUrl)
{
    public static PocGuardValues Off { get; } = new(false, false, string.Empty, 0, string.Empty, string.Empty);

    /// <summary>The port the guard listens on in the pod, the chart's guard.port; an app on the same port would take it.</summary>
    public const int Port = 4180; // not a limit: the guarded chart's fixed listen port (values.yaml guard.port)
}
