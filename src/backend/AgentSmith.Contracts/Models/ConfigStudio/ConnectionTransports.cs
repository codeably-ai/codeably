namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-20-7534g: how codeably reaches an MCP connection over HTTP — auto (try streamable HTTP, fall back to SSE), sse,
/// or streamable_http. A closed set, checked on write; an entry written before, with 'http' or nothing, reads as auto.
/// </summary>
public static class ConnectionTransports
{
    public const string Auto = "auto";
    public const string Sse = "sse";
    public const string StreamableHttp = "streamable_http";

    public static readonly IReadOnlyList<string> All = [Auto, Sse, StreamableHttp];

    /// <summary>The transport an entry means: 'http', empty and null read as auto; any other word as written, lower case.</summary>
    public static string Read(string? transport)
    {
        var word = transport?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(word) || word == "http" ? Auto : word;
    }
}
