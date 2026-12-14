using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-12-14-666ce: the ONE list of known secret shapes, embedded from Resources/SecretShapes/secret-shapes.json. The
/// server's guard reads <see cref="Shapes"/>; GET /api/secret-shapes serves <see cref="Json"/> as it is, so the composer
/// checks against the very file the server does.
/// </summary>
public sealed class SecretShapeList
{
    private const string Resource = "AgentSmith.Application.Resources.SecretShapes.secret-shapes.json";

    private sealed record Document([property: JsonPropertyName("shapes")] IReadOnlyList<SecretShape>? Shapes);

    private readonly Lazy<string> json = new(Load);

    public string Json => json.Value;

    public IReadOnlyList<SecretShape> Shapes => Parse(Json);

    public static IReadOnlyList<SecretShape> Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize<Document>(json)?.Shapes
            ?? throw new InvalidOperationException("The secret shape list holds no 'shapes' array.");
    }

    private static string Load()
    {
        using var stream = typeof(SecretShapeList).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"The secret shape list {Resource} is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
