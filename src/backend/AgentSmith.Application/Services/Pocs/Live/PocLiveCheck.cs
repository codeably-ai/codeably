using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Live;

/// <summary>
/// 2026-12-10-0e50b: GETs a PoC's live root and each path of <see cref="PocExposurePaths"/> through the PoC address probe
/// (no redirects, no body read, loopback and link-local refused). A path is exposed when it answers 2xx with a content type
/// or length other than the root's — a single-page app answers every path with its index, which is not a file of its own.
/// </summary>
public sealed class PocLiveCheck(IPocAddressProbe probe, PocExposurePaths paths)
{
    public async Task<PocLiveResult> RunAsync(Uri origin, TimeSpan timeout, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(origin);
        var root = await probe.ProbeAsync(new Uri(origin, "/"), timeout, ct);
        if (root.Status is null) return new PocLiveResult(origin, root, 0, []);
        var exposed = new List<PocAddressAnswer>();
        foreach (var path in paths.All)
        {
            var answer = await probe.ProbeAsync(new Uri(origin, path), timeout, ct);
            if (IsExposed(answer, root)) exposed.Add(answer);
        }
        return new PocLiveResult(origin, root, paths.All.Count, exposed);
    }

    public static bool IsExposed(PocAddressAnswer answer, PocAddressAnswer root)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(root);
        if (answer.Status is not (>= 200 and < 300)) return false;
        var fallback = root.Status is >= 200 and < 300
            && string.Equals(answer.ContentType, root.ContentType, StringComparison.OrdinalIgnoreCase)
            && answer.ContentLength == root.ContentLength;
        return !fallback;
    }
}
