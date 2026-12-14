using AgentSmith.Application.Services.Secrets;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Extensions;

/// <summary>2026-12-14-666ce: the known secret shapes, as the server embeds them, for the composer's check before a send.
/// identity.read: every signed-in person writes messages somewhere. The list names formats, never a value.</summary>
internal static class SecretShapeEndpoints
{
    internal static WebApplication MapSecretShapeEndpoints(this WebApplication app)
    {
        app.MapGet("/api/secret-shapes", Read).Needs(Permissions.IdentityRead);
        return app;
    }

    internal static IResult Read(SecretShapeList shapes) => Results.Text(shapes.Json, "application/json");
}
