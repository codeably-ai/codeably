namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: who may frame the preview (POC_FRAME_ANCESTORS) — the origin of dialogue.dashboard_url when it
/// is set, else the dashboard origin the PoC's workspace last asked from (Poc.PreviewOrigin, remembered by its wake, url and
/// touch requests, so a wake the chat starts knows it too), else nobody ('none'), as the dev server reads it unset.</summary>
public sealed class PocPreviewFrame(PocsConfigSource config)
{
    public const string Nobody = "'none'";

    public string AncestorsFor(string? rememberedOrigin)
    {
        if (OriginOf(config.All().Dialogue.DashboardUrl) is { } configured) return configured;
        return OriginOf(rememberedOrigin) ?? Nobody;
    }

    /// <summary>What a wake rendered, as Poc.PreviewRendered keeps it: '&lt;host&gt; &lt;frame ancestors&gt; &lt;variables stamp&gt;'
    /// (2026-12-14-666cd: the stamp of <see cref="PocVariablesStamp"/>, so a variable change renders an up preview again).</summary>
    public static string Rendered(string host, string ancestors, string variables) => $"{host} {ancestors} {variables}";

    /// <summary>The scheme, host and port of a URL; null for anything but an absolute http(s) URL.</summary>
    public static string? OriginOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            ? uri.GetLeftPart(UriPartial.Authority) : null;
}
