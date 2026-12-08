using AgentSmith.Application.Services.Pocs.TemplateApp;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the dev image a preview runs — poc-template-dev of the branch's template version, by the digest the
/// release recorded in dev-images.json (77d3a), split into registry and repository for the follow. A version the release
/// recorded no digest for is refused with the sentence why: until CI publishes the image there is nothing to pull.
/// </summary>
public sealed class PocPreviewImage(PocTemplateDevImages images)
{
    public (string? Registry, string? Repository, string? Digest, string? Refusal) Of(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        if (images.Of(version) is not { } image)
            return (null, null, null, $"no dev image is recorded for template version {version.Trim()}: codeably's release publishes "
                + "poc-template-dev for each template version and records its digest in dev-images.json, and this installation "
                + "carries none for it yet");
        var slash = image.Repository.IndexOf('/');
        return slash <= 0
            ? (null, null, null, $"the recorded dev image repository '{image.Repository}' names no registry")
            : (image.Repository[..slash], image.Repository[(slash + 1)..], image.Digest, null);
    }
}
