using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Models;
using StackExchange.Redis;

namespace AgentSmith.Infrastructure.Services.Bus;

/// <summary>
/// 2026-12-07-77d3d: a question's choices, recommended index and batch on the job stream. The older "choices" field
/// holds the labels alone, joined by a bar, so a description never survived it; these carry the whole shape as JSON
/// and are what the bus reads back. 2026-12-14-666cd: and the PoC variable a request_variable question asks for.
/// </summary>
public static class QuestionStreamFields
{
    private const string ChoiceSet = "choiceSet";
    private const string Recommended = "recommendedIndex";
    private const string Batch = "batch";
    private const string PocVariable = "pocVariable";

    /// <summary>The fields a question adds to its stream entry; an absent part writes an empty value.</summary>
    public static NameValueEntry[] Of(DialogQuestion question) =>
    [
        new(ChoiceSet, question.Choices is { Count: > 0 } ? JsonSerializer.Serialize(question.Choices, JsonSerializerOptions.Web) : ""),
        new(Recommended, question.RecommendedIndex?.ToString() ?? ""),
        new(Batch, question.Batch is { Count: > 0 } ? JsonSerializer.Serialize(question.Batch, JsonSerializerOptions.Web) : ""),
        new(PocVariable, question.PocVariable is { } variable ? JsonSerializer.Serialize(variable, JsonSerializerOptions.Web) : ""),
    ];

    /// <summary>The bus message with the choices, recommendation and batch its entry carries.</summary>
    public static BusMessage Read(BusMessage message, IReadOnlyDictionary<string, string?> fields) => message with
    {
        Choices = Parse<List<DialogChoice>>(fields.GetValueOrDefault(ChoiceSet)),
        RecommendedIndex = int.TryParse(fields.GetValueOrDefault(Recommended), out var index) ? index : null,
        Batch = Parse<List<DialogBatchQuestion>>(fields.GetValueOrDefault(Batch)),
        PocVariable = Parse<DialogPocVariable>(fields.GetValueOrDefault(PocVariable)),
    };

    private static T? Parse<T>(string? json) where T : class =>
        string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web);
}
