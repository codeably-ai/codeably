using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Application.Services.Validation;
using AgentSmith.Tests.Architecture;
using FluentAssertions;

namespace AgentSmith.Tests.Validation;

/// <summary>
/// 2026-12-07-b471c: one shared schema is evaluated one call at a time. Without that, 16 threads over one
/// ContextSchemaProvider passed "TBD", "todo" and "n/a" as valid 34-91 times in 200 rounds of 32 calls. The
/// concurrency test caught the missing lock in 4 of 5 runs; the source rule catches a bypass every time.
/// </summary>
public sealed partial class JsonSchemaSerialEvaluationTests
{
    private static readonly string[] Values = ["TBD", "todo", "unknown", "n/a", "???", "Repository", "Layered"];

    [Fact]
    public void EvaluateSerially_OneSchemaManyThreads_JudgesEveryDocumentAsAlone()
    {
        var wrong = 0;
        for (var round = 0; round < 200; round++)
        {
            var schema = new ContextSchemaProvider();
            var rule = new ContextSchemaRule(schema, new ContextDefectReport(new ContextSchemaPointer(schema)));
            Parallel.For(0, 32, new ParallelOptions { MaxDegreeOfParallelism = 16 }, call =>
            {
                var lazy = call % Values.Length < 5;
                var refused = rule.Defect(JsonNode.Parse(Arch(Values[call % Values.Length]))) is not null;
                if (refused != lazy) Interlocked.Increment(ref wrong);
            });
        }

        wrong.Should().Be(0, "a placeholder is refused and an honest value accepted, whatever else evaluates the schema");
    }

    [Fact]
    public void SourceFiles_EvaluateASchema_OnlyThroughTheSerialExtension()
    {
        var raw = ArchitectureSources.HandWrittenBackendFiles()
            .Concat(Directory.EnumerateFiles(ArchitectureSources.TestSourceRoot, "*.cs", SearchOption.AllDirectories))
            .Where(path => !Generated(path) && Path.GetFileName(path) != "JsonSchemaSerialEvaluation.cs")
            .Where(path => File.ReadAllText(path) is var text
                && text.Contains("using Json.Schema;", StringComparison.Ordinal) && RawEvaluate().IsMatch(text))
            .ToList();

        raw.Should().BeEmpty("JsonSchema.Net clears a shared schema's constraints under a concurrent caller; "
            + "evaluate through EvaluateSerially.\n  " + string.Join("\n  ", raw));
    }

    private static string Arch(string pattern) => $$"""
        {
          "meta": { "workdir": "." },
          "stack": { "lang": "C#", "image": "mcr.microsoft.com/dotnet/sdk:8.0" },
          "arch": { "style": ["Layered"], "patterns": [{{JsonSerializer.Serialize(pattern)}}] }
        }
        """;

    private static bool Generated(string path) =>
        path.Split(Path.DirectorySeparatorChar).Any(segment => segment is "bin" or "obj");

    [GeneratedRegex(@"\.Evaluate\(")]
    private static partial Regex RawEvaluate();
}
