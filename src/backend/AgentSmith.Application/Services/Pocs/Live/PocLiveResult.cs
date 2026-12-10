using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Live;

/// <summary>2026-12-10-0e50b: what the live check saw — the root's answer, how many paths it tried and the ones that served
/// something of their own. <see cref="Anonymous"/> is true when the root answered 2xx without a credential.</summary>
public sealed record PocLiveResult(Uri Origin, PocAddressAnswer Root, int Tried, IReadOnlyList<PocAddressAnswer> Exposed)
{
    public bool Reached => Root.Status is not null;

    public bool Anonymous => Root.Status is >= 200 and < 300;

    /// <summary>Notes only: a live check never blocks.</summary>
    public PocScanVerdict Verdict() => new([], [.. AnonymousNote(), .. Exposed.Select(ExposedNote)]);

    public string Sentence()
    {
        var reach = Anonymous
            ? $"answers without sign-in ({Root.Said})"
            : Root.Status is >= 300 and < 400 ? $"does not serve the app to an anonymous caller ({Root.Said}, to {Root.Location})"
            : Root.Status is 401 or 403 ? $"refuses an anonymous caller ({Root.Said})"
            : $"answers {Root.Said}";
        var exposed = Exposed.Count == 0
            ? $"none of the {Tried} checked paths serves a file of its own"
            : $"{Exposed.Count} of {Tried} checked paths serve something of their own: {string.Join(", ", Exposed.Select(e => e.Url.AbsolutePath))}";
        return $"The live address {Origin.GetLeftPart(UriPartial.Authority)} {reach}; {exposed}. These are notes: the deploy is not blocked.";
    }

    private IEnumerable<PocScanFinding> AnonymousNote()
    {
        if (!Anonymous) yield break;
        yield return new PocScanFinding("live:anonymous", PocScanFindingKinds.Note, "live-anonymous", "/", null,
            "The address answers without sign-in",
            $"GET {Root.Url} answered {Root.Said} without a credential: anyone who can reach the address can use the PoC.", null,
            "Put a sign-in in front of the PoC, in the app or at the gateway, if it should not be open to everyone who reaches it.", []);
    }

    private static PocScanFinding ExposedNote(PocAddressAnswer answer) =>
        new($"live:{answer.Url.AbsolutePath}", PocScanFindingKinds.Note, "live-exposed-path", answer.Url.AbsolutePath, null,
            $"{answer.Url.AbsolutePath} is served",
            $"GET {answer.Url} answered {answer.Said} with {answer.ContentType ?? "no content type"}, unlike the root: a file of this name "
            + "may hold configuration, secrets or source.", null,
            "Remove the file from the image or stop serving the path.", []);
}
