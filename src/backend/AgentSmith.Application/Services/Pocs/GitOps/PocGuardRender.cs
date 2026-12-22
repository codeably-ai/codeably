using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: decides, at the GitOps commit, whether a render puts codeably's guard in front of the PoC — only when the
/// PoC's POC_GUARD_KEY is sealed, the target's chart is codeably's and current and the app template places the
/// guard's values (<see cref="PocGuardChartCheck"/>), this release records a guard image, and — for a PoC that signs people
/// in — dialogue.dashboard_url names the sign-in page. Fail closed: a PoC that signs people in and would run (replicas &gt; 0)
/// without its guard is refused, naming Install (2026-12-21-7ca1); a stop, which serves nothing, renders without it.
/// </summary>
public sealed class PocGuardRender(
    PocGuardChartCheck chart, PocTemplateRead template, PocGuardImages images, PocsConfigSource config, Dialogue.DashboardAddress address)
{
    public async Task<(PocRenderInput? Input, string? Refusal)> ApplyAsync(
        IPocGitOpsTree tree, PocGitOpsSubject poc, PocRenderInput input, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(input);
        var signsIn = PocSignInModes.SignsIn(poc.SignInMode);
        var (guard, why) = await GuardAsync(tree, poc, input, signsIn, maxFiles, ct);
        if (guard is not null) return (input with { Guard = guard }, null);
        if (signsIn && input.Desired.Replicas > 0) return (null, Refused(poc, input.Target, why));
        return (input, null);
    }

    /// <summary>The Pocs.GuardState a landed render leaves: rendered when the guard is in front of a PoC that signs in.</summary>
    public static string StateOf(PocGitOpsSubject poc, PocRenderInput input) =>
        input.Guard.Enabled && PocSignInModes.SignsIn(poc.SignInMode) ? PocGuardStates.Rendered : PocGuardStates.None;

    private async Task<(PocGuardValues? Guard, string Why)> GuardAsync(
        IPocGitOpsTree tree, PocGitOpsSubject poc, PocRenderInput input, bool signsIn, int maxFiles, CancellationToken ct)
    {
        if (!input.Seal.HasGuardKey) return (null, $"its {PocGuardNames.GuardKey} is not sealed into the Secret {PocSecretNames.Guard}");
        var (read, unread) = await template.ReadAsync(tree, input.Target, maxFiles, ct);
        if (read is null) return (null, unread!);
        if (await chart.RefusalAsync(tree, input.Target, read, maxFiles, ct) is { } refused) return (null, refused);
        var (image, noImage) = images.Current();
        if (image is null) return (null, noImage!);
        if (input.Port == PocGuardValues.Port) return (null, $"its app listens on port {PocGuardValues.Port}, the guard's own port in the pod; expose another port");
        var dashboard = address.AddressOf(config.All().Dialogue) ?? string.Empty; // 2026-12-21-4b12
        if (signsIn && dashboard.Length == 0) return (null, $"{Handlers.EnsurePocSignInHandler.DashboardUrlKey} is not set, so the guard has no sign-in page");
        if (dashboard.Length > 0 && !IsAddress(dashboard)) return (null, $"{Handlers.EnsurePocSignInHandler.DashboardUrlKey} is not an http(s) address");
        return (new PocGuardValues(true, !signsIn, image.Reference, poc.PocId, dashboard, signsIn ? dashboard : string.Empty), string.Empty);
    }

    /// <summary>An absolute http(s) address without quotes or whitespace — it is placed into the PoC's YAML as a quoted value.</summary>
    private static bool IsAddress(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && !url.Any(c => c == '"' || char.IsWhiteSpace(c));

    private static string Refused(PocGitOpsSubject poc, PocTargetConfig target, string why) =>
        $"'{poc.Name}' signs people in ({poc.SignInMode ?? "mode unknown"}), so it runs only behind codeably's guard, and the guard "
        + $"cannot be rendered: {why}. A pocs.admin runs Install on target '{target.Name}' with its gateway set (PoC targets → "
        + "Install pipeline and charts), then the PoC is rendered again; until then only a stop renders";
}
