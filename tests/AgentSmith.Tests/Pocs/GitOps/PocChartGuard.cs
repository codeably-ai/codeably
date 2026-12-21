namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: a chart template's text as Helm renders it with guard.enabled false or true, for the guard's
/// conditionals only — a line '{{- if .Values.guard.enabled }}' opens one (if, range and with of its own are counted),
/// '{{- else }}' and '{{- end }}' at its depth close it; the branch not taken is dropped, every other directive left as
/// written.
/// </summary>
internal static class PocChartGuard
{
    private const string GuardIf = "{{- if .Values.guard.enabled }}";

    public static string Off(string text) => Text(text, false);

    public static string On(string text) => Text(text, true);

    private static string Text(string text, bool on)
    {
        var kept = new List<string>();
        var stack = new Stack<(bool Guard, bool Emitting)>();
        foreach (var line in text.Split('\n'))
        {
            var directive = line.Trim();
            var emitting = stack.Count == 0 || stack.Peek().Emitting;
            if (Opens(directive))
            {
                var guard = directive == GuardIf;
                stack.Push((guard, guard ? emitting && on : emitting));
                if (!guard && emitting) kept.Add(line);
                continue;
            }
            if (stack.Count > 0 && stack.Peek().Guard && directive is "{{- else }}" or "{{- end }}")
            {
                stack.Pop();
                var outer = stack.Count == 0 || stack.Peek().Emitting;
                if (directive == "{{- else }}") stack.Push((true, outer && !on));
                continue;
            }
            if (stack.Count > 0 && !stack.Peek().Guard && directive == "{{- end }}") stack.Pop();
            if (emitting) kept.Add(line);
        }
        return string.Join('\n', kept);
    }

    private static bool Opens(string directive) =>
        new[] { "{{- if ", "{{- range ", "{{- with " }.Any(o => directive.StartsWith(o, StringComparison.Ordinal));
}
