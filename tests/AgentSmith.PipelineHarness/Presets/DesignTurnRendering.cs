using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace AgentSmith.PipelineHarness.Presets;

/// <summary>
/// 2026-12-06-9801a: what a design turn's first model call carries, as one text — every message in order with its
/// role, then every tool in order with its name, its description and its parameter schema. The golden pins compare
/// this text byte for byte.
/// </summary>
internal static class DesignTurnRendering
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static string Of(IReadOnlyList<ChatMessage> messages, ChatOptions? options)
    {
        var text = new StringBuilder();
        for (var i = 0; i < messages.Count; i++)
        {
            text.Append($"=== message {i} ({messages[i].Role.Value}) ===\n").Append(messages[i].Text).Append('\n');
            // A part the model sees that is not text — an image, a file — is named, so its arrival changes the pin.
            foreach (var part in messages[i].Contents.Where(c => c is not TextContent))
                text.Append($"--- part {Part(part)} ---\n");
        }
        if (options is not null) Options(text, options);
        foreach (var tool in options?.Tools ?? [])
        {
            text.Append($"=== tool {tool.Name} ===\n").Append(tool.Description).Append('\n');
            if (tool is AIFunctionDeclaration function)
                text.Append("--- schema ---\n").Append(JsonSerializer.Serialize(function.JsonSchema, Indented)).Append('\n');
        }
        return text.ToString();
    }

    private static string Part(AIContent part) => part is DataContent data
        ? $"{data.GetType().Name} {data.MediaType} {Convert.ToHexString(SHA256.HashData(data.Data.Span))}"
        : part.GetType().Name;

    // The settings beside the tools that change what the model is asked; none is set on a design turn today.
    private static void Options(StringBuilder text, ChatOptions options)
    {
        if (options.Instructions is { } instructions) text.Append("=== instructions ===\n").Append(instructions).Append('\n');
        if (options.ToolMode is { } mode) text.Append($"=== tool mode {mode} ===\n");
        if (options.ResponseFormat is { } format) text.Append($"=== response format {format.GetType().Name} ===\n");
    }
}
