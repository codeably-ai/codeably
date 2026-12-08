using AgentSmith.Application.Services.Pocs.GitOps;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: a preview's one file &lt;deploy_root&gt;/&lt;key&gt;-preview.yaml — its own header line (so
/// <see cref="PocDeployFile.IsOurs"/> never takes it for a PoC's, whatever the PoC is called), then the filled preview
/// template, the ConfigMap poc-config and the sealed documents, written by <see cref="PocYamlWriter"/>.
/// </summary>
public sealed class PocPreviewFile
{
    public string Header(string key) => $"# codeably: the preview app of PoC {key}; every preview commit rewrites this file";

    public string Compose(string key, IReadOnlyList<YamlMappingNode> rendered, IReadOnlyList<YamlMappingNode> sealedDocuments)
    {
        ArgumentNullException.ThrowIfNull(rendered);
        ArgumentNullException.ThrowIfNull(sealedDocuments);
        return $"{Header(key)}\n{PocYamlWriter.Write(rendered.Concat(sealedDocuments))}";
    }

    /// <summary>Whether <paramref name="text"/> is the preview file codeably writes for <paramref name="key"/>.</summary>
    public bool IsOurs(string text, string key)
    {
        ArgumentNullException.ThrowIfNull(text);
        var end = text.IndexOf('\n');
        return (end < 0 ? text : text[..end]).TrimEnd('\r') == Header(key);
    }
}
