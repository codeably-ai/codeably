namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: who may frame the preview (POC_FRAME_ANCESTORS) — the origin of dialogue.dashboard_url when it
/// is set, else the dashboard origin that asked for the wake, else nobody ('none'), as the dev server reads it unset.</summary>
public sealed class PocPreviewFrame(PocsConfigSource config)
{
    public const string Nobody = "'none'";

    public string AncestorsFor(string? requestOrigin)
    {
        if (OriginOf(config.All().Dialogue.DashboardUrl) is { } configured) return configured;
        return OriginOf(requestOrigin) ?? Nobody;
    }

    private static string? OriginOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            ? uri.GetLeftPart(UriPartial.Authority) : null;
}
