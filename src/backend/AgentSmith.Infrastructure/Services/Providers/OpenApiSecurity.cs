using System.Text.Json;

namespace AgentSmith.Infrastructure.Services.Providers;

/// <summary>2026-12-10-0e50c: reads an OpenAPI security requirement list.</summary>
internal static class OpenApiSecurity
{
    /// <summary>A security requirement list secures an operation when it names at least one requirement and none of
    /// them is the empty one — <c>security: []</c> declares the operation public, and an empty object <c>{}</c> among
    /// the alternatives lets a caller through without credentials.</summary>
    internal static bool Secures(JsonElement security) =>
        security.ValueKind == JsonValueKind.Array
        && security.GetArrayLength() > 0
        && security.EnumerateArray().All(r => r.ValueKind == JsonValueKind.Object && r.EnumerateObject().Any());
}
