using System.Text;
using System.Text.Json;

namespace AgentSmith.Infrastructure.Services.Providers.Source;

/// <summary>
/// 2026-12-21-09b1a: the <c>roles</c> claim of an Entra access token — the application permissions consented for the app in
/// Entra. Read from the payload only: the token was just issued to this server over TLS, and nothing here trusts it beyond
/// asking what it says it may do. A token naming no roles carries none; one that is not a JWT throws (FormatException or
/// JsonException), so the caller refuses rather than reads past a grant it could not see.
/// </summary>
internal static class EntraTokenRoles
{
    public static IReadOnlyList<string> Of(string token)
    {
        var parts = (token ?? string.Empty).Split('.');
        if (parts.Length != 3) throw new FormatException("The access token is not a JWT.");
        using var payload = JsonDocument.Parse(Decode(parts[1]));
        return payload.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array
            ? [.. roles.EnumerateArray().Select(r => r.GetString()).OfType<string>()] : [];
    }

    private static string Decode(string segment)
    {
        var padded = segment.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(padded));
    }
}
