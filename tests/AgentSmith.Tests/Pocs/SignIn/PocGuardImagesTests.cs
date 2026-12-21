using AgentSmith.Application.Services.Pocs.SignIn;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the guard image is pinned by the digest recorded for the template version; none recorded refuses,
/// naming the version.</summary>
public sealed class PocGuardImagesTests
{
    private const string Repository = "ghcr.io/codeably-ai/poc-guard";

    [Fact]
    public void PocGuardImages_NoDigest_Refused()
    {
        var (image, refusal) = PocGuardImages.Given(Repository, new Dictionary<string, string> { ["1.2.0"] = "sha256:aa" }, "1.3.0").Current();

        image.Should().BeNull();
        refusal.Should().Contain("1.3.0").And.Contain("guard-images.json");
    }

    [Fact]
    public void Current_ARecordedVersion_IsPinnedByDigest()
    {
        var (image, refusal) = PocGuardImages.Given(Repository, new Dictionary<string, string> { ["1.3.0"] = "sha256:bb" }, "1.3.0").Current();

        refusal.Should().BeNull();
        image.Should().Be(new PocGuardImage(Repository, "sha256:bb"));
    }
}
