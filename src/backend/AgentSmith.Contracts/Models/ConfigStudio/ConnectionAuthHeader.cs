namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-21-428a: the header an MCP connection's secret is sent in. Absent or empty: Authorization: Bearer &lt;secret&gt;.
/// A name is an RFC 7230 token and none of the headers that shape or route the request (Host, Cookie, Content-*, Proxy-*,
/// the hop-by-hop ones) or that the MCP transport sets itself. One rule for the studio write and the client on use, because
/// an entry from YAML or an import never passed the studio.
/// </summary>
public static class ConnectionAuthHeader
{
    public const string Default = "Authorization";

    private const string TokenSymbols = "!#$%&'*+-.^_`|~";

    private static readonly HashSet<string> Refused = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Cookie", "Transfer-Encoding", "Connection", "Upgrade", "Keep-Alive", "TE", "Trailer",
        "Accept", "Mcp-Session-Id", "Mcp-Protocol-Version", "Last-Event-ID",
    };

    private static readonly string[] RefusedPrefixes = ["Content-", "Proxy-"];

    /// <summary>The header name an entry means: trimmed, or null when it names none (the Bearer default).</summary>
    public static string? Read(string? header) => string.IsNullOrWhiteSpace(header) ? null : header.Trim();

    /// <summary>The refusal naming <c>mcp_servers.&lt;id&gt;.auth_header</c>, or null when the name may carry the secret.</summary>
    public static string? Refusal(string connectionId, string? header)
    {
        if (Read(header) is not { } name) return null;
        if (!name.All(IsTokenChar))
            return $"Connection '{connectionId}' names '{name}' as its secret header (mcp_servers.{connectionId}.auth_header); a header name holds only letters, digits and {TokenSymbols}.";
        return Refused.Contains(name) || RefusedPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))
            ? $"Connection '{connectionId}' names '{name}' as its secret header (mcp_servers.{connectionId}.auth_header); that header shapes or routes the request itself and cannot carry a secret."
            : null;
    }

    private static bool IsTokenChar(char c) => char.IsAsciiLetterOrDigit(c) || TokenSymbols.Contains(c);
}
