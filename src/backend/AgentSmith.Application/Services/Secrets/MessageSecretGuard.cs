using System.Text.RegularExpressions;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-12-14-666ce: refuses a person's message that holds a known secret shape (<see cref="SecretShapeList"/>), at every
/// intake before anything stores it or a model reads it. Only listed formats are caught — a plain password or an unlisted
/// key passes — and the refusal names the shape, never the text. Nothing here logs.
/// </summary>
public sealed class MessageSecretGuard
{
    private readonly IReadOnlyList<(SecretShape Shape, Regex Regex)> shapes;

    public MessageSecretGuard(SecretShapeList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        shapes = [.. list.Shapes.Select(shape => (shape, Compile(shape)))];
    }

    /// <summary>The first listed shape the text holds, in list order; null when it holds none.</summary>
    public SecretShapeMatch? Find(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        foreach (var (shape, regex) in shapes)
            if (regex.Match(text) is { Success: true } match)
            {
                var value = match.Groups[shape.ValueGroup];
                return new SecretShapeMatch(shape, value.Index, value.Length);
            }
        return null;
    }

    /// <summary>The sentence a refused message is answered with, or null when the text holds no listed shape.</summary>
    public string? Refusal(string? text) => Find(text) is { } match ? Sentence(match.Shape) : null;

    public static string Sentence(SecretShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return $"This message looks like it holds {shape.Label}, so it was not sent or stored. Store the value as a secret "
            + $"and write ${{{shape.SuggestedName}}} in its place.";
    }

    // Every quantifier in the list is bounded, so a long paste costs at most a bounded scan per start position here and in
    // the composer's engine alike (about 200 ms for 450k characters of near starts, measured).
    private static Regex Compile(SecretShape shape) => new(shape.Pattern,
        RegexOptions.CultureInvariant | (shape.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));
}
