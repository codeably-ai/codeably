namespace AgentSmith.Server.Services.Config;

/// <summary>
/// 2026-12-07-cadc: the id a studio entity route was addressed with. ASP.NET Core routing decodes every escape
/// in a route value except <c>%2F</c>, so an id holding a slash (a repo whose id is its URL) arrives with its
/// slashes still encoded. Only that one escape is turned back: decoding the whole value again would turn an id
/// that literally holds <c>%41</c> into <c>A</c>.
/// </summary>
internal static class ConfigRouteId
{
    /// <summary>The route value with each <c>%2F</c> (either case) turned back into a slash.</summary>
    public static string Decode(string routeValue) =>
        routeValue.Replace("%2F", "/", StringComparison.OrdinalIgnoreCase);
}
