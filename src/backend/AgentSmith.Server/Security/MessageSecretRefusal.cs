using AgentSmith.Application.Services.Secrets;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-14-666ce: how a message intake answers a text that holds a known secret shape — 422 with the guard's one
/// sentence naming the shape, before anything is opened, stored or dispatched. The text is never echoed or logged.
/// </summary>
internal static class MessageSecretRefusal
{
    // The embedded list is the same one the container holds; a context without services is guarded by it too.
    private static readonly Lazy<MessageSecretGuard> Embedded = new(() => new MessageSecretGuard(new SecretShapeList()));

    /// <summary>The 422 for the first of the texts that holds a listed shape; null when none does.</summary>
    public static IResult? Of(HttpContext ctx, params string?[] texts)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var guard = ctx.RequestServices?.GetService<MessageSecretGuard>() ?? Embedded.Value;
        foreach (var text in texts)
            if (guard.Refusal(text) is { } sentence)
                return Results.Json(new { error = sentence }, statusCode: StatusCodes.Status422UnprocessableEntity);
        return null;
    }
}
