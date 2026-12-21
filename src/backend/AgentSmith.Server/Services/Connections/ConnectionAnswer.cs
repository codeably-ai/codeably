namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: what an assignment route answers — the picker's list, or a status with the sentence naming why
/// (an empty one: the empty 404 of what is not the caller's).
/// </summary>
internal sealed record ConnectionAnswer(int Status, IReadOnlyList<ConnectionChoiceView>? Connections, string? Error = null)
{
    public static ConnectionAnswer NotFound { get; } = new(StatusCodes.Status404NotFound, null);

    public static ConnectionAnswer Ok(IReadOnlyList<ConnectionChoiceView> connections) => new(StatusCodes.Status200OK, connections);

    public static ConnectionAnswer Refused(int status, string error) => new(status, null, error);

    public IResult Result() => Connections is { } list ? Results.Ok(new { connections = list })
        : Error is null ? Results.StatusCode(Status) : Results.Json(new { error = Error }, statusCode: Status);
}
