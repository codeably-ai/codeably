using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: the viewer token a guard hands the app on every request, as the guard signs it (devserver/src/signed-value.js):
/// 'v1.&lt;base64url(json)&gt;.&lt;base64url(HMAC-SHA256(viewer key, "viewer.v1." + base64url(json)))&gt;', the json
/// {"poc","sub","name","exp"}. The version leads, so a later format is told apart and this one stays readable. Read here
/// for the data layer (2026-12-20-7534c), which takes the PoC and the person from it alone.
/// </summary>
public sealed class PocViewerTokens(ILogger<PocViewerTokens> logger)
{
    public const string Header = "x-codeably-viewer";

    /// <summary>What a viewer token is signed for; a preview's maker parameter is signed for <see cref="MakerPurpose"/>.</summary>
    public const string ViewerPurpose = "viewer";
    public const string MakerPurpose = "maker";
    private const string Version = "v1";

    /// <summary>The claims of a token this key signed that has not expired; null for any other.</summary>
    public PocViewerClaims? Read(byte[] viewerKey, string? token, DateTimeOffset now, string purpose = ViewerPurpose)
    {
        ArgumentNullException.ThrowIfNull(viewerKey);
        var parts = (token ?? string.Empty).Split('.');
        if (parts.Length != 3 || parts[0] != Version) return null;
        var expected = Signature(viewerKey, purpose, parts[1]);
        var given = Encoding.ASCII.GetBytes(parts[2]);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), given)) return null;
        var claims = Parse(parts[1]);
        return claims is not null && claims.Expires >= now.ToUnixTimeSeconds() ? claims : null;
    }

    /// <summary>2026-12-20-7534c: the PoC a token CLAIMS, read before its signature is checked — only to pick the key it must
    /// verify under; nothing else may be taken from it. Null when it names none.</summary>
    public long? ClaimedPoc(string? token)
    {
        var parts = (token ?? string.Empty).Split('.');
        return parts.Length == 3 && parts[0] == Version ? Parse(parts[1])?.PocId : null;
    }

    /// <summary>A value over <paramref name="claims"/> — a viewer token as a guard sends it, or (purpose maker) the maker a
    /// preview address names.</summary>
    public string Sign(byte[] viewerKey, PocViewerClaims claims, string purpose = ViewerPurpose)
    {
        ArgumentNullException.ThrowIfNull(claims);
        var payload = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(
            new Wire(claims.PocId, claims.Principal, claims.Name, claims.Expires)));
        return $"{Version}.{payload}.{Signature(viewerKey, purpose, payload)}";
    }

    private static string Signature(byte[] key, string purpose, string payload) =>
        Base64Url.EncodeToString(HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{purpose}.{Version}.{payload}")));

    private PocViewerClaims? Parse(string payload)
    {
        try
        {
            var wire = JsonSerializer.Deserialize<Wire>(Base64Url.DecodeFromChars(payload));
            return wire is { Sub.Length: > 0 } ? new PocViewerClaims(wire.Poc, wire.Sub, wire.Name ?? string.Empty, wire.Exp) : null;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            // A signed payload that does not parse was not written by a guard of this format.
            logger.LogDebug(ex, "A signed viewer token's payload did not parse");
            return null;
        }
    }

    private sealed record Wire(
        [property: JsonPropertyName("poc")] long Poc, [property: JsonPropertyName("sub")] string Sub,
        [property: JsonPropertyName("name")] string? Name, [property: JsonPropertyName("exp")] long Exp);
}
