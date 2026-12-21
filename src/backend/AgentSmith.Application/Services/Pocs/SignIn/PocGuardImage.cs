namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the guard image of one release, pinned by the digest it recorded.</summary>
public sealed record PocGuardImage(string Repository, string Digest)
{
    /// <summary>The image reference a deployment pulls: repository@digest.</summary>
    public string Reference => $"{Repository}@{Digest}";
}
