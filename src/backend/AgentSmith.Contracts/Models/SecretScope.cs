using System.Globalization;

namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-11-23-933dg: whose a stored secret value is — the installation's (a catalog secret) or one PoC's (a variable of
/// that PoC). <see cref="Text"/> is what the store's Scope column holds: 'installation' or 'poc:&lt;id&gt;'.
/// 2026-11-30-9f35a: or one project's — 'project:&lt;id&gt;', the id its config row's (ConfigEntities.Id), so a name of
/// any length fits and a project re-created under the same name is a new id holding nothing.
/// </summary>
public sealed record SecretScope
{
    public const string InstallationText = "installation";
    private const string PocPrefix = "poc:";
    private const string ProjectPrefix = "project:";
    private const string PocPreviewPrefix = "poc-preview:";
    private const string A2aPushPrefix = "a2a-push:";
    private const string PocGuardPrefix = "poc-guard:";
    private const string DelegatedPrefix = "delegated:";
    private const string PreviewPrefix = "preview:";

    /// <summary>The Scope column's width: 'project:' plus a long id (27 characters) fits.</summary>
    public const int MaxLength = 32; // not a limit: the column width 'project:' + a 64-bit id fits in

    /// <summary>The stored Name column's width (StoredSecrets.Name), so also the longest PoC variable name.</summary>
    public const int NameMaxLength = 200; // not a limit: the StoredSecrets.Name column width

    private SecretScope(SecretScopeKind kind, string text, long? id) => (Kind, Text, Id) = (kind, text, id);

    public static SecretScope Installation { get; } = new(SecretScopeKind.Installation, InstallationText, null);

    public static SecretScope Poc(long pocId) =>
        new(SecretScopeKind.Poc, PocPrefix + pocId.ToString(CultureInfo.InvariantCulture), pocId);

    /// <summary>2026-11-30-9f35a: the scope of the project whose config row is <paramref name="projectEntityId"/>.</summary>
    public static SecretScope Project(long projectEntityId) =>
        new(SecretScopeKind.Project, ProjectPrefix + projectEntityId.ToString(CultureInfo.InvariantCulture), projectEntityId);

    /// <summary>2026-12-07-77d3e: the scope of one PoC's preview app — 'poc-preview:&lt;id&gt;', apart from the PoC's variables, so
    /// nothing of it is sealed into the PoC and the variables page never shows it.</summary>
    public static SecretScope PocPreview(long pocId) =>
        new(SecretScopeKind.PocPreview, PocPreviewPrefix + pocId.ToString(CultureInfo.InvariantCulture), pocId);

    /// <summary>2026-12-20-7534a: the scope of one PoC's guard — 'poc-guard:&lt;id&gt;', holding POC_GUARD_KEY apart from the PoC's
    /// variables, so it is never listed, written by the variables route or sealed into the app's secret.</summary>
    public static SecretScope PocGuard(long pocId) =>
        new(SecretScopeKind.PocGuard, PocGuardPrefix + pocId.ToString(CultureInfo.InvariantCulture), pocId);

    /// <summary>2026-12-20-7534d: the scope of one person's delegated grant — 'delegated:&lt;id&gt;', the id its DelegatedGrants
    /// row's, holding the grant's refresh token; never listed, never read by a run, deleted with the grant.</summary>
    public static SecretScope Delegated(long grantId) =>
        new(SecretScopeKind.Delegated, DelegatedPrefix + grantId.ToString(CultureInfo.InvariantCulture), grantId);
    /// <summary>2026-12-20-7534j: the scope of one branch preview — 'preview:&lt;id&gt;', the id its Previews row's, holding its
    /// sync token and view key apart from every PoC's, so its urls never sign with another preview's key.</summary>
    public static SecretScope Preview(long previewId) =>
        new(SecretScopeKind.Preview, PreviewPrefix + previewId.ToString(CultureInfo.InvariantCulture), previewId);

    /// <summary>2026-12-15-4d80c: the scope of one A2A push notification config — 'a2a-push:&lt;id&gt;', the id its
    /// A2aPushConfigs row's, holding the webhook's credentials and token.</summary>
    public static SecretScope A2aPush(long configRowId) =>
        new(SecretScopeKind.A2aPush, A2aPushPrefix + configRowId.ToString(CultureInfo.InvariantCulture), configRowId);

    public SecretScopeKind Kind { get; }

    public string Text { get; }

    private long? Id { get; }

    /// <summary>The PoC whose variable this is; null for any other scope.</summary>
    public long? PocId => Kind == SecretScopeKind.Poc ? Id : null;

    /// <summary>2026-11-30-9f35a: the config row of the project whose value this is; null for any other scope.</summary>
    public long? ProjectEntityId => Kind == SecretScopeKind.Project ? Id : null;

    /// <summary>2026-12-15-4d80c: the A2aPushConfigs row whose webhook values these are; null for any other scope.</summary>
    public long? A2aPushConfigId => Kind == SecretScopeKind.A2aPush ? Id : null;

    public bool IsInstallation => Kind == SecretScopeKind.Installation;

    /// <summary>The scope a stored Scope column names; null when it names none.</summary>
    public static SecretScope? Parse(string? text)
    {
        if (string.Equals(text, InstallationText, StringComparison.Ordinal)) return Installation;
        if (IdAfter(text, PocPrefix) is { } poc) return Poc(poc);
        if (IdAfter(text, PocPreviewPrefix) is { } preview) return PocPreview(preview); // 2026-12-07-77d3e
        if (IdAfter(text, A2aPushPrefix) is { } push) return A2aPush(push); // 2026-12-15-4d80c
        if (IdAfter(text, PocGuardPrefix) is { } guard) return PocGuard(guard); // 2026-12-20-7534a
        if (IdAfter(text, DelegatedPrefix) is { } grant) return Delegated(grant); // 2026-12-20-7534d
        if (IdAfter(text, PreviewPrefix) is { } branchPreview) return Preview(branchPreview); // 2026-12-20-7534j
        return IdAfter(text, ProjectPrefix) is { } project ? Project(project) : null;
    }

    public override string ToString() => Text;

    private static long? IdAfter(string? text, string prefix) =>
        text is not null && text.StartsWith(prefix, StringComparison.Ordinal)
        && long.TryParse(text[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
}
