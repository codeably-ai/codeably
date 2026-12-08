using AgentSmith.Application.Services.Pocs.TemplateApp;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.TemplateApp;

/// <summary>2026-12-07-77d3a: the dev image of a template version comes from the dev-images.json the release keeps; a
/// version it never pushed has none.</summary>
public sealed class PocTemplateDevImagesTests
{
    [Fact]
    public void Of_AVersionTheReleaseNeverPushed_IsNull()
    {
        new PocTemplateDevImages().Of("0.0.0-never").Should().BeNull();
    }

    [Fact]
    public void Reference_PinsTheRepositoryByDigest()
    {
        new PocTemplateDevImage("ghcr.io/example/poc-template-dev", "sha256:abc").Reference
            .Should().Be("ghcr.io/example/poc-template-dev@sha256:abc");
    }

    [Fact]
    public void AddPocTemplateApp_RegistersTheFilesTheZipAndTheDevImages()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddPocTemplateApp();

        services.Select(s => s.ServiceType).Should().Contain([typeof(PocTemplateAppFiles), typeof(PocTemplateAppZip), typeof(PocTemplateDevImages)]);
    }
}
