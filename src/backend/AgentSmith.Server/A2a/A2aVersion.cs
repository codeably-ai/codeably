using Microsoft.Extensions.Primitives;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the A2A version a request asks for — the A2A-Version header, else the A2A-Version query
/// parameter — compared on Major.Minor alone (A2A 1.0 §3.6). Only 1.0 is served; none means 0.3, which is not.
/// </summary>
internal static class A2aVersion
{
    public const string Name = "A2A-Version";
    public const string Served = "1.0";

    /// <summary>Throws -32009 naming 1.0 unless the request asks for 1.0.</summary>
    public static void Check(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var asked = First(request.Headers[Name]) ?? First(request.Query[Name]);
        var parts = (asked ?? string.Empty).Trim().Split('.');
        if (parts.Length < 2 || parts[0] != "1" || parts[1] != "0") throw A2aErrors.Version(asked);
    }

    private static string? First(StringValues values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
