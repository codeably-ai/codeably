using System.Text;
using System.Text.Json;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Infrastructure.Services.Security;

/// <summary>
/// 2026-12-10-0e50d: reads iat and exp from a found JWT's payload (base64url JSON, signature not checked). Returns
/// null when the text is not shaped like a JWT, so any secret pattern's match can be handed in.
/// </summary>
public sealed class JwtLifetimeReader
{
    public TokenLifetime? Read(string value)
    {
        var parts = value.Split('.');
        if (parts.Length != 3 || !parts[0].StartsWith("eyJ", StringComparison.Ordinal)) return null;
        try
        {
            using var payload = JsonDocument.Parse(Decode(parts[1]));
            return new TokenLifetime(true, Seconds(payload.RootElement, "iat"), Seconds(payload.RootElement, "exp"));
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            return TokenLifetime.Unreadable;
        }
    }

    private static byte[] Decode(string segment)
    {
        var base64 = segment.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
    }

    private static DateTimeOffset? Seconds(JsonElement root, string claim) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(claim, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
