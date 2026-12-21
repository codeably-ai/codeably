using AgentSmith.Contracts.Data;

namespace AgentSmith.Server.Services.Data;

/// <summary>2026-12-20-7534c: a data layer answer as HTTP — the value as JSON, a refusal as its sentence: 403 when the
/// caller may not read the connection, 400 when the query breaks a rule of its slice, 502 when the source failed.</summary>
internal static class DataAnswers
{
    public static IResult Result<T>(DataAnswer<T> answer, Func<T, object> body) where T : class =>
        answer.Value is { } value ? Results.Ok(body(value)) : Results.Text(answer.Refusal, "text/plain", statusCode: answer.Kind switch
        {
            DataRefusalKind.Invalid => StatusCodes.Status400BadRequest,
            DataRefusalKind.Failed => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status403Forbidden,
        });
}
