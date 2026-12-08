using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>
/// 2026-12-07-77d3a: the dev images (poc-template-dev) the release pushed, one per template version, read from the
/// embedded dev-images.json the release workflow keeps — so a preview pins its image by digest without asking a
/// registry. A version the release never pushed has none.
/// </summary>
public sealed class PocTemplateDevImages
{
    private const string Resource = "AgentSmith.Application.Resources.PocTemplateDevImages.dev-images.json";

    private static readonly Lazy<Recorded> Embedded = new(Read);
    private readonly Recorded? _given;

    /// <summary>The record the release embedded.</summary>
    public PocTemplateDevImages()
    {
    }

    private PocTemplateDevImages(Recorded given) => _given = given;

    /// <summary>2026-12-07-77d3e: a given record in place of the embedded one, so a preview can be planned against a digest
    /// before the release has recorded any.</summary>
    public static PocTemplateDevImages Given(string repository, IReadOnlyDictionary<string, string> digests)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        ArgumentNullException.ThrowIfNull(digests);
        return new PocTemplateDevImages(new Recorded(repository, new Dictionary<string, string>(digests)));
    }

    /// <summary>The dev image of template <paramref name="version"/>, or null when none was recorded for it.</summary>
    public PocTemplateDevImage? Of(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var recorded = _given ?? Embedded.Value;
        return recorded.Digests.TryGetValue(version.Trim(), out var digest)
            ? new PocTemplateDevImage(recorded.Repository, digest)
            : null;
    }

    private static Recorded Read()
    {
        using var stream = typeof(PocTemplateDevImages).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"'{Resource}' is not embedded");
        return JsonSerializer.Deserialize<Recorded>(stream)
            ?? throw new InvalidOperationException($"'{Resource}' holds no record");
    }

    private sealed record Recorded(
        [property: JsonPropertyName("repository")] string Repository,
        [property: JsonPropertyName("digests")] Dictionary<string, string> Digests);
}
