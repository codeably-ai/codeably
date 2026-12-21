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

    /// <summary>2026-12-21-0b32: whether the root sent an anonymous caller to <paramref name="signInPage"/> (codeably's
    /// /poc-sign-in) with a 302 — the guard in front of a PoC that signs people in.</summary>
    public bool RedirectsTo(string signInPage) =>
        Root is { Status: 302, Location: { } to } && Uri.TryCreate(Root.Url, to, out var went)
        && Uri.TryCreate(signInPage, UriKind.Absolute, out var page) && went.GetLeftPart(UriPartial.Path) == page.GetLeftPart(UriPartial.Path);

    /// <summary>2026-12-21-0b32: the notes, and for a PoC that signs people in (<paramref name="signInPage"/> set) whose root
    /// does not redirect there a block: its guard is not running, so the PoC is open.</summary>
    public PocScanVerdict Verdict(string? signInPage) =>
        signInPage is null || RedirectsTo(signInPage) ? Verdict() : new([GuardMissing(signInPage)], Verdict().Notes);

    private PocScanFinding GuardMissing(string signInPage) =>
        new("live:guard", PocScanFindingKinds.Note, "live-guard-missing", "/", null, "The sign-in guard is not in front of the PoC",
            $"GET {Root.Url} answered {Root.Said}{(Root.Location is { } to ? $" to {to}" : string.Empty)}, not 302 to {signInPage}: "
            + "the PoC signs people in, but its address does not send an anonymous caller to sign in.", null,
            "Adopt codeably's chart on the PoC's target and render the PoC again, or stop it.", []);
}
