using System.Reflection;
using System.Text.RegularExpressions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.ChatIdentity;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Server.Services.FrontDesk;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-07-a771b: chat text names the Settings field an administrator acts in, never a config key. Every public
/// line of the chat reply classes is rendered with plain sample values, so a line added later is checked too.
/// </summary>
public sealed class ChatReplyLinesTests
{
    private static readonly Regex SnakeCaseWord = new(@"\b[a-z0-9]+(_[a-z0-9]+)+\b", RegexOptions.Compiled);

    [Fact]
    public void ChatReplyLines_NameNoConfigKey()
    {
        var lines = Lines(new ChatLinkReplies()).Concat(Lines(new ChatThreadReplies())).Concat(Lines(new FrontDeskReplies())).ToList();

        lines.Should().HaveCountGreaterThan(15, "every public line is rendered");
        lines.Should().AllSatisfy(line =>
        {
            line.Should().NotContain("dialogue.");
            SnakeCaseWord.IsMatch(line).Should().BeFalse($"'{line}' names no snake_case key");
        });
    }

    private static IEnumerable<string> Lines(object replies) =>
        replies.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.ReturnType == typeof(string))
            .SelectMany(m => Arguments(m.GetParameters()).Select(args => (string)m.Invoke(replies, args)!));

    // One argument list per sample: each completion outcome is its own line, every other parameter one plain value.
    private static IEnumerable<object[]> Arguments(ParameterInfo[] parameters)
    {
        var outcomes = parameters.Any(p => p.ParameterType == typeof(ChatLinkCompletionResult))
            ? Enum.GetValues<ChatLinkCompletionOutcome>() : [ChatLinkCompletionOutcome.Linked];
        return outcomes.Select(outcome => parameters.Select(p => Sample(p.ParameterType, outcome)).ToArray());
    }

    private static object Sample(Type type, ChatLinkCompletionOutcome outcome) => type switch
    {
        _ when type == typeof(string) => "slack",
        _ when type == typeof(int) => 2,
        _ when type == typeof(bool) => true,
        _ when type == typeof(ChatLinkCompletionResult) => new ChatLinkCompletionResult(outcome, 2, "alice"),
        _ => throw new InvalidOperationException($"No sample value for {type.Name}"),
    };
}
