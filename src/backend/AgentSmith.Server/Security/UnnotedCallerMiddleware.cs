namespace AgentSmith.Server.Security;

/// <summary>2026-12-20-7534a: marks the caller of a route carrying <see cref="UnnotedCaller"/> between authentication and
/// authorization, where the permission check would otherwise note them.</summary>
internal sealed class UnnotedCallerMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.GetEndpoint()?.Metadata.GetMetadata<UnnotedCaller>() is not null) UnnotedCaller.Mark(http.User);
        return next(http);
    }
}
