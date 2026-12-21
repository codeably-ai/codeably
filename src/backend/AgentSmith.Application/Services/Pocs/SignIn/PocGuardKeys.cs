using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: the keys a guard works with, all from one secret. POC_GUARD_KEY is 32 random bytes in base64url; two
/// keys are derived from its text with HKDF-SHA256 — 'exchange', whose base64url is the Basic password of POST /exchange,
/// and 'viewer', which signs x-codeably-viewer and the guard's session cookie — so neither use can stand in for the other.
/// A preview's POC_VIEW_KEY derives its viewer key the same way. The guard (devserver/src/guard-keys.js) derives the same.
/// </summary>
public sealed class PocGuardKeys
{
    public const string ExchangeInfo = "exchange";
    public const string ViewerInfo = "viewer";
    private const int KeyBytes = 32; // not a limit: an HMAC-SHA256 key

    /// <summary>A new POC_GUARD_KEY.</summary>
    public string Mint() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(KeyBytes));

    /// <summary>The key derived from <paramref name="secret"/> for <paramref name="info"/>.</summary>
    public byte[] Derive(string secret, string info)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), KeyBytes, [], Encoding.UTF8.GetBytes(info));
    }

    /// <summary>The Basic password a guard presents to the exchange.</summary>
    public string ExchangePassword(string guardKey) => Base64Url.EncodeToString(Derive(guardKey, ExchangeInfo));

    /// <summary>Whether <paramref name="presented"/> is the exchange password of <paramref name="guardKey"/>, compared in
    /// constant time.</summary>
    public bool IsExchangePassword(string guardKey, string? presented)
    {
        var expected = Encoding.UTF8.GetBytes(ExchangePassword(guardKey));
        var given = Encoding.UTF8.GetBytes(presented ?? string.Empty);
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }
}
