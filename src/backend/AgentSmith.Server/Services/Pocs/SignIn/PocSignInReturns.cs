namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: where a viewer may return to after signing in — a path on the PoC itself. A relative path that names
/// no other host, or an https URL on the PoC's own host, read as its path and query; anything else is refused, so the
/// sign-in can never be used to send someone elsewhere with a code.
/// </summary>
internal sealed class PocSignInReturns
{
    /// <summary>The path and query to return to, or null when <paramref name="asked"/> leads off the PoC's host.</summary>
    public string? PathOn(string host, string? asked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var text = string.IsNullOrWhiteSpace(asked) ? "/" : asked.Trim();
        if (text.StartsWith('/')) return IsLocal(text) ? text : null;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return null;
        if (!string.Equals(uri.Authority, host, StringComparison.OrdinalIgnoreCase) || uri.UserInfo.Length > 0) return null;
        return uri.PathAndQuery;
    }

    // '//host' and '/\host' are read by a browser as another host.
    private static bool IsLocal(string path) =>
        !(path.Length > 1 && (path[1] == '/' || path[1] == '\\')) && !path.Any(char.IsControl);
}
