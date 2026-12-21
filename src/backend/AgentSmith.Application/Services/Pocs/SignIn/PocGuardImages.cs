using System.Text.Json;
using System.Text.Json.Serialization;
using AgentSmith.Application.Services.Pocs.TemplateApp;

namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: the guard image (poc-guard) a published PoC runs in front of its app — built by codeably's release from
/// the template's devserver/src and pinned by the digest the release recorded in the embedded guard-images.json, under the
/// template version this release ships (the guard's code is part of the template tree, so its version is the template's).
/// A release whose version has no digest recorded yet refuses a guarded render, naming the version.
/// </summary>
public sealed class PocGuardImages
{
    private const string Resource = "AgentSmith.Application.Resources.PocGuardImages.guard-images.json";

    private static readonly Lazy<Recorded> Embedded = new(Read);
    private readonly Recorded? _given;
    private readonly string _version;

    /// <summary>The record and the template version this release embedded.</summary>
    public PocGuardImages(PocTemplateAppFiles template)
    {
        ArgumentNullException.ThrowIfNull(template);
        _version = template.Version();
    }

    private PocGuardImages(Recorded given, string version) => (_given, _version) = (given, version);

    /// <summary>A given record and version in place of the embedded ones, for a test.</summary>
    public static PocGuardImages Given(string repository, IReadOnlyDictionary<string, string> digests, string version) =>
        new(new Recorded(repository, new Dictionary<string, string>(digests)), version);

    /// <summary>The guard image this release runs, or the sentence why there is none.</summary>
    public (PocGuardImage? Image, string? Refusal) Current()
    {
        var recorded = _given ?? Embedded.Value;
        return recorded.Digests.TryGetValue(_version, out var digest)
            ? (new PocGuardImage(recorded.Repository, digest), null)
            : (null, $"no guard image is recorded for template version {_version}: codeably's release publishes poc-guard "
                + "and records its digest in guard-images.json, and this installation carries none for it yet; "
                + "a PoC that signs people in is not rendered without its guard");
    }

    private static Recorded Read()
    {
        using var stream = typeof(PocGuardImages).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"'{Resource}' is not embedded");
        return JsonSerializer.Deserialize<Recorded>(stream) ?? throw new InvalidOperationException($"'{Resource}' holds no record");
    }

    private sealed record Recorded(
        [property: JsonPropertyName("repository")] string Repository,
        [property: JsonPropertyName("digests")] Dictionary<string, string> Digests);
}
