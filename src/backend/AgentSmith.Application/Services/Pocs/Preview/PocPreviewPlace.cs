using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: where a preview lives on its target — its namespace &lt;poc namespace&gt;-preview (refused over 63
/// characters) and its host &lt;address&gt;-preview from domain_pattern — or why it cannot: no pattern, or another live PoC
/// already holding that address or the key &lt;key&gt;-preview (an old address or key ending in -preview), named.
/// </summary>
public sealed class PocPreviewPlace(IPocPreviewStore store)
{
    public async Task<(string? Namespace, string? Host, string? Refusal)> ResolveAsync(
        PocPreviewSubject poc, PocTargetConfig target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(target);
        var ns = PocPreviewNames.Namespace(poc.Name);
        if (ns.Length > PocPreviewNames.MaxNamespaceChars)
            return (null, null, $"the preview's namespace {ns} is longer than {PocPreviewNames.MaxNamespaceChars} characters, which Kubernetes refuses");
        var address = PocPreviewNames.Address(poc.Address);
        if (target.HostOf(address) is not { } host)
            return (null, null, $"pocs.targets[].domain_pattern of target '{target.Name}' is empty; the preview's host is made from it");
        if (await store.HolderAsync(target.Name, address, PocPreviewNames.File(poc.Name), poc.PocId, ct) is { } holder)
            return (null, null, $"the preview's host {host} belongs to the PoC '{holder}' (its address or key ends in {PocPreviewNames.Suffix}); "
                + "change that PoC's address first");
        return (ns, host, null);
    }
}
