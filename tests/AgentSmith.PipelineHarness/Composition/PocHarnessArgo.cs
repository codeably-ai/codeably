using System.Runtime.CompilerServices;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.PipelineHarness.Composition;

/// <summary>
/// 2026-11-23-c81ec: the target's Argo CD and cluster, faked for a composition run the way auto-sync behaves — an
/// Application poc-&lt;name&gt; exists while deploy/&lt;name&gt;.yaml (2026-12-01-f674: one file per PoC) on main holds a
/// Deployment (2026-12-07-77d3c: or an Application whose chart values carry it), is Synced and Healthy, and its live Deployment is exactly what that document declares (image, checksum
/// annotation, replicas), all of it ready. So whichever PoC's commit moved the branch last, each follow reads its own file.
/// </summary>
internal sealed class PocHarnessArgo(Func<string[], Task<string>> origin) : IArgoCdClientFactory, IArgoCdClient
{
    internal int Reads { get; private set; }

    public IArgoCdClient Create(PocArgoConfig argo) => this;

    public IArgoCdClient Create(PocArgoConfig argo, string token) => this;

    public Task<ArgoProbe> ProbeAsync(CancellationToken cancellationToken) => Task.FromResult(new ArgoProbe(true, "harness"));

    public async Task<ArgoApplicationState?> GetApplicationAsync(string name, CancellationToken cancellationToken)
    {
        Reads++;
        return await LiveAsync(name) is null ? null : new ArgoApplicationState("Synced", "Healthy", null, "Succeeded", null);
    }

    public Task<ArgoApplicationState?> RefreshAsync(string name, CancellationToken cancellationToken) => GetApplicationAsync(name, cancellationToken);

    // 2026-12-10-0bcea: the harness's auto-sync needs no app-of-apps; a follow refreshes none.
    public Task<string?> FindParentAsync(string child, ArgoParentHint hint, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    public async Task<IReadOnlyList<ArgoLiveDeployment>> GetLiveDeploymentsAsync(string application, CancellationToken cancellationToken) =>
        await LiveAsync(application) is { } live
            ? [new ArgoLiveDeployment("app", [live.Image], live.Checksum, live.Replicas, 1, 1, live.Replicas, live.Replicas)]
            : [];

    // 2026-12-17-3524b: the harness's Argo CD raises no events; a follow polls.
    public async IAsyncEnumerable<ArgoApplicationState> WatchApplicationAsync(string name, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        yield break;
    }

    // 2026-12-07-77d3c: the starter is an Application over the starter chart, whose Deployment takes image, checksum and
    // replicas from the values; a template of plain manifests declares the Deployment itself.
    private async Task<(string Image, string? Checksum, int Replicas)?> LiveAsync(string application)
    {
        var documents = await DocumentsAsync(application);
        if (documents.FirstOrDefault(d => Kind(d) == "Application") is { } app
            && Child(Child(Child(app, "spec"), "source"), "helm") is { } helm && Child(helm, "valuesObject") is { } values)
            return (Text(values, "image")!, Text(values, "variablesChecksum"), Count(Text(values, "replicas")));
        if (documents.FirstOrDefault(d => Kind(d) == "Deployment") is not { } deployment) return null;
        var spec = Child(deployment, "spec")!;
        var template = Child(spec, "template")!;
        var container = ((YamlSequenceNode)Child(template, "spec")!["containers"]).Cast<YamlMappingNode>().First(c => Text(c, "name") == "app");
        return (Text(container, "image")!, Text(Child(Child(template, "metadata"), "annotations")!, "codeably.ai/variables-checksum"), Count(Text(spec, "replicas")));
    }

    private async Task<IReadOnlyList<YamlMappingNode>> DocumentsAsync(string application)
    {
        var text = await origin(["show", $"main:deploy/{application["poc-".Length..]}.yaml"]);
        if (!text.Contains("kind: Deployment", StringComparison.Ordinal) && !text.Contains("kind: Application", StringComparison.Ordinal)) return [];
        var stream = new YamlStream();
        stream.Load(new StringReader(text));
        return [.. stream.Documents.Select(d => d.RootNode).OfType<YamlMappingNode>()];
    }

    private static string? Kind(YamlMappingNode document) => Text(document, "kind");

    private static YamlMappingNode? Child(YamlMappingNode? node, string key) =>
        node is not null && node.Children.TryGetValue(new YamlScalarNode(key), out var child) ? child as YamlMappingNode : null;

    private static string? Text(YamlMappingNode node, string key) =>
        node.Children.TryGetValue(new YamlScalarNode(key), out var value) ? (value as YamlScalarNode)?.Value : null;

    private static int Count(string? text) => int.Parse(text ?? "0", System.Globalization.CultureInfo.InvariantCulture);
}
