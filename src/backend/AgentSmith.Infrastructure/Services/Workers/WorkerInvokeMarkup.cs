using System.Text.Json;
using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.Workers;

namespace AgentSmith.Infrastructure.Services.Workers;

/// <summary>
/// 2026-12-11-3e9a: the Claude CLI, run without tools of its own, sometimes asks for a tool in its native markup —
/// <c>&lt;invoke name="read_file"&gt;&lt;parameter name="path"&gt;…&lt;/parameter&gt;&lt;/invoke&gt;</c> — instead of the
/// JSON envelope. Read as text, that request was taken for the master's final answer: four of four worker-mode scan
/// masters ended so after 2-4 calls (seen once 2026-12-11-b7d4 logged the answer). A parameter value that reads as JSON
/// (a number, a boolean, an object, an array) is taken as that JSON, anything else as a string, which is how the
/// markup carries typed arguments.
/// </summary>
internal static partial class WorkerInvokeMarkup
{
    public static bool TryRead(string raw, out IReadOnlyList<WorkerToolCall> calls)
    {
        calls = [.. Invoke().Matches(raw).Select(m => new WorkerToolCall(m.Groups["name"].Value, Arguments(m.Groups["body"].Value)))];
        return calls.Count > 0;
    }

    private static JsonElement Arguments(string body)
    {
        var arguments = new Dictionary<string, JsonElement>();
        foreach (Match parameter in Parameter().Matches(body))
            arguments[parameter.Groups["name"].Value] = Value(parameter.Groups["value"].Value);
        return JsonSerializer.SerializeToElement(arguments);
    }

    private static JsonElement Value(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length > 0 && (char.IsDigit(trimmed[0]) || trimmed[0] is '-' or '{' or '[' || trimmed is "true" or "false"))
        {
            try { return JsonDocument.Parse(trimmed).RootElement.Clone(); }
            catch (JsonException) { /* not JSON: the value is the text */ }
        }
        return JsonSerializer.SerializeToElement(text);
    }

    [GeneratedRegex("""<(?:\w+:)?invoke name="(?<name>[^"]+)">(?<body>.*?)</(?:\w+:)?invoke>""", RegexOptions.Singleline)]
    private static partial Regex Invoke();

    [GeneratedRegex("""<(?:\w+:)?parameter name="(?<name>[^"]+)">(?<value>.*?)</(?:\w+:)?parameter>""", RegexOptions.Singleline)]
    private static partial Regex Parameter();
}
