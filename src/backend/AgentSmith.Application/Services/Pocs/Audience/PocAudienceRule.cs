using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: whether a PoC's audience stays inside its technical connections' frames and its privacy confirmation
/// still covers what it discloses — asked by the PocAudienceGate step before a deploy commits, by the admission on every
/// sign-in and app call, and before a maker adds a viewer. Frames are persons only: with a technical connection the PoC
/// must be named and its makers and viewers together at most the smallest max_people. Without one, nothing is refused.
/// </summary>
public static class PocAudienceRule
{
    /// <summary>The sentence why the audience is refused, or null.</summary>
    public static string? WhyNot(PocAudience audience, IReadOnlyList<PocConnectionFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return FrameRefusal(audience.Title, audience.Mode, audience.Members.Count, frames)
            ?? PocPrivacyStaleness.WhyNot(audience, frames);
    }

    /// <summary>Why <paramref name="people"/> people in <paramref name="mode"/> are outside the frames, or null.</summary>
    public static string? FrameRefusal(string title, string mode, int people, IReadOnlyList<PocConnectionFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0) return null;
        if (mode != PocSignInModes.Named)
            return $"'{title}' shows data from the technical connection '{frames[0].Name}', so only the people its makers name may "
                + $"open it; it is {mode}. Switch it to named under People.";
        var tightest = frames.Where(f => f.MaxPeople is not null).OrderBy(f => f.MaxPeople).FirstOrDefault();
        if (tightest?.MaxPeople is not { } most || people <= most) return null;
        var note = string.IsNullOrWhiteSpace(tightest.Note) ? string.Empty : $" ({tightest.Note.Trim()})";
        return $"'{title}' admits {people} people, but the connection '{tightest.Name}' lets its data reach at most {most}{note}. "
            + "Remove someone, or ask the connection's owner to widen its frame.";
    }
}
