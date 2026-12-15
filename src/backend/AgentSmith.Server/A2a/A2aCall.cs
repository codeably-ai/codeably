using System.Diagnostics;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: one method call — its params, the caller's Authorization header (every act goes through the
/// server's own routes with it), and the wait budget that started when the request arrived.
/// </summary>
internal sealed record A2aCall(JsonObject Params, string? Authorization, A2aBudget Budget);

/// <summary>
/// 2026-12-15-4d80a: dialogue.a2a_wait_seconds counted from the request's arrival — one budget a SendMessage spends on
/// waiting for its conversation to open and then for the turn to settle, so the two waits never add up past it.
/// </summary>
internal sealed record A2aBudget(long Started, int Seconds)
{
    public const string Key = "dialogue.a2a_wait_seconds";

    public static A2aBudget StartingNow(int seconds) => new(Stopwatch.GetTimestamp(), Math.Max(0, seconds));

    public TimeSpan Left
    {
        get
        {
            var left = TimeSpan.FromSeconds(Seconds) - Stopwatch.GetElapsedTime(Started);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>The status text of a blocking call answered past the wait: the value, the reason and the key.</summary>
    public string StillWorking(string conversation) =>
        $"No reply yet: the turn is still running. SendMessage waited {Seconds} seconds ({Key}), so that it answers "
        + "before the ingress and the dashboard's proxy cut a silent request at 300 seconds; a turn can take a few "
        + $"minutes. Call GetTask with id \"{conversation}\" for the reply.";
}

/// <summary>2026-12-15-4d80a: one A2A method of the JSON-RPC binding; its result is the JSON-RPC result.</summary>
internal interface IA2aMethod
{
    string Name { get; }

    Task<object> InvokeAsync(A2aCall call, CancellationToken ct);
}
