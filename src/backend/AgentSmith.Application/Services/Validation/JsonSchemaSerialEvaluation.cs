using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace AgentSmith.Application.Services.Validation;

/// <summary>
/// 2026-12-07-b471c: evaluates a <see cref="JsonSchema"/> one call at a time. JsonSchema.Net 7.x caches its
/// evaluation constraints on the schema instance and clears them whenever a call's options object differs from
/// the last one's — so two threads over one shared schema can judge a document against constraints the other just
/// cleared, and a lazy placeholder such as "TBD" passed as valid. Every schema here is shared (a DI singleton, the
/// library's static meta-schemas), so every evaluation goes through this lock on the instance.
/// </summary>
public static class JsonSchemaSerialEvaluation
{
    public static EvaluationResults EvaluateSerially(
        this JsonSchema schema, JsonNode? instance, EvaluationOptions options)
    {
        ArgumentNullException.ThrowIfNull(schema);
        lock (schema) return schema.Evaluate(instance, options);
    }

    public static EvaluationResults EvaluateSerially(
        this JsonSchema schema, JsonElement instance, EvaluationOptions options)
    {
        ArgumentNullException.ThrowIfNull(schema);
        lock (schema) return schema.Evaluate(instance, options);
    }
}
