using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: whether an exchange comes from the PoC's own guard — HTTP Basic with the PoC's id as the user and the
/// base64url of the key derived from its POC_GUARD_KEY ('exchange') as the password, compared in constant time. A PoC
/// without a stored key, or one whose key does not open, proves nothing.
/// </summary>
internal sealed class PocGuardCredentials(IPocVariableValues values, PocGuardKeys keys)
{
    /// <summary>The PoC the header proves, or null.</summary>
    public async Task<long?> ProvenPocAsync(string? authorization, CancellationToken ct)
    {
        if (!AuthenticationHeaderValue.TryParse(authorization, out var header)
            || !string.Equals(header.Scheme, "Basic", StringComparison.OrdinalIgnoreCase) || header.Parameter is null) return null;
        var (user, password) = Split(header.Parameter);
        if (!long.TryParse(user, NumberStyles.None, CultureInfo.InvariantCulture, out var pocId)) return null;
        var stored = await values.ReadGuardAsync(pocId, ct);
        if (!stored.Values.TryGetValue(PocGuardNames.GuardKey, out var key)) return null;
        return keys.IsExchangePassword(key.Reveal(), password) ? pocId : null;
    }

    private static (string? User, string? Password) Split(string parameter)
    {
        Span<byte> bytes = stackalloc byte[parameter.Length];
        if (!Convert.TryFromBase64String(parameter, bytes, out var written)) return (null, null);
        var text = Encoding.UTF8.GetString(bytes[..written]);
        var colon = text.IndexOf(':', StringComparison.Ordinal);
        return colon < 0 ? (null, null) : (text[..colon], text[(colon + 1)..]);
    }
}
