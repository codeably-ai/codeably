using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: who may frame the preview (POC_FRAME_ANCESTORS) — the origin of dialogue.dashboard_url when it
/// is set, else the dashboard origin the PoC's workspace last asked from (Previews.Origin, remembered by its wake, url and
/// touch requests, so a wake the chat starts knows it too), else nobody ('none'), as the dev server reads it unset.
/// 2026-12-21-4b12: the CODEABLY_DASHBOARD_ORIGIN fallback comes after the remembered origin, so a second dashboard origin
/// keeps its frame.</summary>
public sealed class PocPreviewFrame(PocsConfigSource config, Dialogue.DashboardAddress address)
{
    public const string Nobody = "'none'";

    public string AncestorsFor(string? rememberedOrigin)
    {
        var resolved = address.Of(config.All().Dialogue);
        if (resolved.Source == DashboardAddressSources.Setting && OriginOf(resolved.Address) is { } configured) return configured;
        return OriginOf(rememberedOrigin) ?? OriginOf(resolved.Address) ?? Nobody;
    }

    /// <summary>What a wake rendered, as Previews.Rendered keeps it: '&lt;host&gt; &lt;frame ancestors&gt; &lt;variables stamp&gt;'
    /// (2026-12-14-666cd: the stamp of <see cref="PocVariablesStamp"/>, so a variable change renders an up preview again).</summary>
    public static string Rendered(string host, string ancestors, string variables) => $"{host} {ancestors} {variables}";

    /// <summary>The scheme, host and port of a URL; null for anything but an absolute http(s) URL.</summary>
    public static string? OriginOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            ? uri.GetLeftPart(UriPartial.Authority) : null;
}
