namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-20-7534e: pocs.audience.privacy_notice — the notice a maker confirms before a PoC that shows a technical
/// connection's data deploys, in English and German. {connections} is replaced by the connections' names, {audience} by the
/// names of everyone the PoC admits. The defaults are the text the operator approved on 2026-12-21; an empty text reads its
/// default.
/// </summary>
public sealed class PocPrivacyNoticeConfig
{
    public const string Key = "pocs.audience.privacy_notice";

    public const string DefaultEn = "This PoC shows data from {connections}. After signing in, {audience} can use this data. "
        + "Please confirm that using this data complies with the data security policies and that these users may see it.";

    public const string DefaultDe = "Dieser PoC zeigt Daten aus {connections}. Diese Daten können nach der Anmeldung von {audience} "
        + "genutzt werden. Bestätigen Sie bitte, dass die Nutzung dieser Daten den Datensicherheitsbestimmungen entspricht und die "
        + "Nutzer diese sehen dürfen.";

    public string? En { get; set; } = DefaultEn;

    public string? De { get; set; } = DefaultDe;

    /// <summary>The English text, its default when empty (a method, so the configuration never writes it back).</summary>
    public string EnText() => string.IsNullOrWhiteSpace(En) ? DefaultEn : En;

    /// <summary>The German text, its default when empty.</summary>
    public string DeText() => string.IsNullOrWhiteSpace(De) ? DefaultDe : De;
}
