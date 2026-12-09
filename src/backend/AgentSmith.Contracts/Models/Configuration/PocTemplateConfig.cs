namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-09-06d8: the PoC templates the PoCs page offers for download, from <c>pocs.template</c>. An admin may upload the
/// installation's own template; <see cref="OfferCodeably"/> says whether codeably's template is offered beside it. Without
/// an upload codeably's template is always offered. Chat a PoC always builds from codeably's template, whatever this says.
/// </summary>
public sealed class PocTemplateConfig
{
    public const string OfferCodeablyKey = "pocs.template.offer_codeably";

    /// <summary>Whether codeably's template is offered beside an uploaded one.</summary>
    public bool OfferCodeably { get; set; } = true;
}
