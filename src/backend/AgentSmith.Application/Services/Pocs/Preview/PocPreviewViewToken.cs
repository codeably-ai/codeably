using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the short-lived token an iframe opens a preview with, signed exactly as the dev server verifies it
/// (77d3a's view-guard.js): '&lt;exp&gt;.&lt;base64url(HMAC-SHA256(POC_VIEW_KEY, "view:" + exp))&gt;', exp in unix seconds,
/// carried as ?codeably_view=. The dev server exchanges it for its own session cookie.
/// </summary>
public sealed class PocPreviewViewToken(TimeProvider clock)
{
    public const string Parameter = "codeably_view";

    /// <summary>2026-12-20-7534a: the second parameter, naming the maker who opened the preview — signed with the viewer key
    /// derived from POC_VIEW_KEY for the purpose 'maker' (PocViewerTokens); a guard before 1.3.0 ignores it.</summary>
    public const string MakerParameter = "codeably_viewer";

    /// <summary>How long the iframe address holds: the time between handing it out and the browser loading it.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(120); // not a limit: a signed link's expiry, bounding no input

    public (string Token, DateTimeOffset Expires) Sign(string viewKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(viewKey);
        var expires = clock.GetUtcNow() + Lifetime;
        var exp = expires.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(viewKey), Encoding.UTF8.GetBytes("view:" + exp));
        return ($"{exp}.{Base64Url(mac)}", expires);
    }

    /// <summary>The iframe src for the preview at <paramref name="host"/>.</summary>
    public static string Url(string host, string token) => $"https://{host}/?{Parameter}={Uri.EscapeDataString(token)}";

    /// <summary>2026-12-20-7534a: the iframe src naming the maker too.</summary>
    public static string Url(string host, string token, string maker) =>
        $"{Url(host, token)}&{MakerParameter}={Uri.EscapeDataString(maker)}";

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
