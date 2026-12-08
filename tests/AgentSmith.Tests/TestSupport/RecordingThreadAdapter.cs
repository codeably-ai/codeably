using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;

namespace AgentSmith.Tests.TestSupport;

/// <summary>A chat platform that records what was posted to which thread, and answers
/// <see cref="ReplyEndpointFor"/> with what the test told it.</summary>
internal sealed class RecordingThreadAdapter(string platform, string? replyEndpoint = null) : IChatThreadAdapter
{
    public string Platform => platform;

    public List<(ChatThread Thread, string Text)> Posts { get; } = [];

    public List<(ChatThread Thread, DialogQuestion Question)> Questions { get; } = [];

    public string? ReplyEndpointFor(string channelId) => replyEndpoint;

    /// <summary>2026-12-08-c513a: a text post that throws, as a platform outage does.</summary>
    public bool PostFails { get; set; }

    public Task PostAsync(ChatThread thread, string text, CancellationToken cancellationToken)
    {
        if (PostFails) throw new HttpRequestException("the platform is down");
        lock (Posts) Posts.Add((thread, text));
        return Task.CompletedTask;
    }

    /// <summary>2026-11-11-205fh: a post that throws, as a platform outage does.</summary>
    public bool Fails { get; set; }

    /// <summary>2026-12-06-d153b: the posted questions whose buttons were cleared, with what became of them.</summary>
    public List<(ChatThread Thread, string MessageId, string Outcome)> Cleared { get; } = [];

    public Task ClearQuestionAsync(
        ChatThread thread, string messageId, string questionText, string outcome, CancellationToken cancellationToken)
    {
        lock (Cleared) Cleared.Add((thread, messageId, outcome));
        return Task.CompletedTask;
    }

    /// <summary>2026-12-07-dce3b: what went to a person privately; the pointer also lands in <see cref="Posts"/>, as the
    /// platforms post it to the thread once the text arrived.</summary>
    public List<(ChatThread Thread, ChatPrivateAddress To, string Text, string Pointer)> Private { get; } = [];

    /// <summary>2026-12-07-dce3b: a private post the platform could not deliver.</summary>
    public bool RefusesPrivate { get; set; }

    public async Task<bool> PostPrivatelyAsync(
        ChatThread thread, ChatPrivateAddress to, string text, string pointer, CancellationToken cancellationToken)
    {
        if (RefusesPrivate) return false;
        lock (Private) Private.Add((thread, to, text, pointer));
        await PostAsync(thread, pointer, cancellationToken);
        return true;
    }

    /// <summary>2026-12-08-c513a: the messages a busy sign was shown on, and taken off, in order.</summary>
    public List<(string Action, string? MessageId)> Busy { get; } = [];

    /// <summary>2026-12-08-c513a: how often this platform's busy sign must be shown again; none by default.</summary>
    public TimeSpan? BusyRepeat { get; set; }

    /// <summary>2026-12-08-c513a: what showing the sign throws — an HttpClient timeout is a TaskCanceledException.</summary>
    public Exception? ShowThrows { get; set; }

    public Task ShowBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken)
    {
        if (ShowThrows is { } thrown) throw thrown;
        lock (Busy) Busy.Add(("show", messageId));
        return Task.CompletedTask;
    }

    public Task ClearBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken)
    {
        lock (Busy) Busy.Add(("clear", messageId));
        return Task.CompletedTask;
    }

    public Task<PostedMessage> PostQuestionAsync(ChatThread thread, DialogQuestion question, CancellationToken cancellationToken)
    {
        if (Fails) throw new HttpRequestException("the platform is down");
        lock (Questions) Questions.Add((thread, question));
        return Task.FromResult(new PostedMessage($"m-{Questions.Count}"));
    }
}
