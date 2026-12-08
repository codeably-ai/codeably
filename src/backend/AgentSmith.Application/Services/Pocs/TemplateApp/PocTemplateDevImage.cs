namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>2026-12-07-77d3a: the dev image of one template version, pinned by the digest the release recorded.</summary>
public sealed record PocTemplateDevImage(string Repository, string Digest)
{
    /// <summary>The image reference a deployment pulls: repository@digest.</summary>
    public string Reference => $"{Repository}@{Digest}";
}
