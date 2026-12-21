using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: what a privacy confirmation covers — each technical connection's disclosure (its slice and masked
/// columns) as a SHA-256 fingerprint, and the audience's member keys — and the one token naming the whole of it, which the
/// confirm route compares with the one the maker was shown, so nobody confirms what they did not read.
/// </summary>
public static class PocPrivacyFingerprint
{
    public static string Of(PocConnectionFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return Hash(frame.Disclosure);
    }

    /// <summary>The confirmation of what the PoC discloses now, by <paramref name="by"/> at <paramref name="atTicks"/>.</summary>
    public static PocPrivacyConfirmation Confirm(PocAudience audience, IReadOnlyList<PocConnectionFrame> frames, string by, long atTicks)
    {
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(frames);
        return new PocPrivacyConfirmation(
            [.. audience.Members.Select(m => m.Key).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
            frames.ToDictionary(f => f.Name, Of, StringComparer.Ordinal), by, atTicks);
    }

    /// <summary>The token of what the PoC discloses now — equal for equal audiences and disclosures.</summary>
    public static string Token(PocAudience audience, IReadOnlyList<PocConnectionFrame> frames)
    {
        var confirmation = Confirm(audience, frames, string.Empty, 0);
        var connections = confirmation.Connections.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}");
        return Hash(string.Join('\n', confirmation.Audience.Concat(["--"]).Concat(connections)));
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
