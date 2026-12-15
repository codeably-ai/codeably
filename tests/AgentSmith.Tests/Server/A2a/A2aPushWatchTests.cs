using System.Net;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.A2a;
using AgentSmith.Tests.Server.Mcp.Talk;
using FluentAssertions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: a task's push watch over a scripted turn — WORKING once and then the settled Task to every webhook,
/// with its Authorization and token; a Create on a WORKING task starts the watch and a second Create joins it; a deleted
/// conversation is CANCELED once, to the webhooks read last; a webhook whose values do not open is skipped; the watch
/// ends idle and on a refused read; a failed POST is logged without url or secret and does not stop the others.
/// </summary>
public sealed class A2aPushWatchTests
{
    private const string HookA = "https://93.184.216.34/a";
    private const string HookB = "https://93.184.216.34/b";
    private const string Registrant = AgentSmith.Server.Services.SpecDialog.SpecDialogOwnership.AnonymousOwner;
    private readonly A2aRig _rig = new() { PushEnabled = true };

    // Where a message sent into the opened conversation lands: after its two turns, with no question.
    private static readonly TalkMark Sent = new(2, null, true);

    [Fact]
    public async Task ATurn_PostsWorkingThenTheSettledTask_ToEveryWebhookWithItsHeaders()
    {
        Turn().OnRead = r => { if (r.Reads == 3) Reply(r); };
        await AddAsync("p-1", HookA);
        await AddAsync("p-2", HookB);

        await WatchAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task INPUT_REQUIRED");
        _rig.Push.Webhooks.Said(HookB).Should().Equal("WORKING", "task INPUT_REQUIRED");
        var post = _rig.Push.Webhooks.Posts.First(p => p.Url == HookA);
        (post.Authorization, post.Token, post.MediaType).Should().Be(("Bearer cred-p-1", "tok-p-1", "application/a2a+json"));
        _rig.Push.Webhooks.Posts.Last().Body["task"]!["status"]!["message"]!["parts"]![0]!["text"]!.GetValue<string>()
            .Should().Be("Which footer?");
    }

    [Fact]
    public async Task ARegisteredWebhook_ThenANonBlockingSend_ReceivesWorkingAndTheInputRequiredTask()
    {
        using var answered = new ManualResetEventSlim();
        var reply = 0;
        var routes = _rig.Opened("d-1");
        routes.OnPost = (r, _) => r.Computing = true;
        routes.OnRead = r => { if (Interlocked.Exchange(ref reply, 0) == 1) Reply(r); };
        _rig.Push.Clock.OnPoll = poll =>
        {
            if (poll == 1) answered.Wait();
            if (poll == 2) Interlocked.Exchange(ref reply, 1);
        };

        await _rig.CallAsync("CreateTaskPushNotificationConfig",
            new { taskId = "d-1", id = "p-1", url = HookA, authentication = new { scheme = "Bearer", credentials = "c-1" } });
        var task = await _rig.SendMessageAsync(new
        {
            message = new { messageId = "m2", role = "ROLE_USER", parts = new[] { new { text = "And the footer?" } }, taskId = "d-1" },
            configuration = new { returnImmediately = true },
        });
        answered.Set();
        await _rig.Push.Dispatched.SettleAsync();

        A2aRig.State(task).Should().Be("TASK_STATE_WORKING");
        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task INPUT_REQUIRED");
        _rig.Push.Webhooks.Posts.Should().OnlyContain(p => p.Authorization == "Bearer c-1");
    }

    [Fact]
    public async Task CreateOnAWorkingTask_StartsAWatch_AndASecondCreateJoinsIt()
    {
        using var released = new ManualResetEventSlim();
        var settle = 0;
        Turn().OnRead = r => { if (Interlocked.Exchange(ref settle, 0) == 1) Reply(r); };
        _rig.Push.Clock.OnPoll = poll => { if (poll == 2) released.Wait(); };

        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-2", url = HookB });
        Interlocked.Exchange(ref settle, 1);
        released.Set();
        await _rig.Push.Dispatched.SettleAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task INPUT_REQUIRED");
        _rig.Push.Webhooks.Said(HookB).Should().Equal("WORKING", "task INPUT_REQUIRED");
    }

    [Fact]
    public async Task AReplySentFromInsideTheSettledPost_GetsItsOwnWatch_WorkingAndSettled()
    {
        using var released = new ManualResetEventSlim();
        using var sent = new ManualResetEventSlim();
        var (settle, replied) = (0, 0);
        _rig.Push.Clock.OnPoll = poll =>
        {
            if (poll == 2) released.Wait();
            if (Volatile.Read(ref replied) == 1) sent.Wait(); // the second watch polls once the reply is in
        };
        var routes = Turn();
        routes.OnPost = (r, _) => r.Computing = true;
        routes.OnRead = r => { if (Interlocked.Exchange(ref settle, 0) == 1) Reply(r); };
        _rig.Push.Webhooks.OnPost = async post =>
        {
            if (post.Said != "task INPUT_REQUIRED" || Interlocked.Exchange(ref replied, 1) == 1) return;
            await _rig.SendMessageAsync(new
            {
                message = new { messageId = "m3", role = "ROLE_USER", parts = new[] { new { text = "The dark one" } }, taskId = "d-1" },
                configuration = new { returnImmediately = true },
            });
            Interlocked.Exchange(ref settle, 1);
            sent.Set();
        };

        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        Interlocked.Exchange(ref settle, 1);
        released.Set();
        await _rig.Push.Dispatched.SettleAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal(["WORKING", "task INPUT_REQUIRED", "WORKING", "task INPUT_REQUIRED"],
            "the first watch freed its slot before its settled POST, so the reply did not join a watch that was ending");
    }

    [Fact]
    public async Task ASendThatJoinsAWatch_MovesItToItsOwnMark_SoTheSettledPostIsForItsTurn()
    {
        using var arranged = new ManualResetEventSlim();
        var routes = _rig.Opened("d-1");
        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        routes.OnPost = (r, _) => { r.Transcript.Add(("user", "next")); r.Computing = true; };
        _rig.Push.Clock.OnPoll = poll =>
        {
            if (poll == 1) arranged.Wait();
            if (poll == 2) Reply(routes, "Done B");
        };

        await _rig.SendMessageAsync(NonBlocking("m-a", "Add a footer"));
        routes.Transcript.Add(("assistant", "Done A")); // A's reply, while the turn still runs
        await _rig.SendMessageAsync(NonBlocking("m-b", "And a header"));
        routes.Computing = false; // between the turns: A's reply alone must not end the watch
        arranged.Set();
        await _rig.Push.Dispatched.SettleAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task INPUT_REQUIRED");
        Text(_rig.Push.Webhooks.Posts[^1]).Should().Be("Done B");
    }

    [Fact]
    public async Task ANewWatch_StartedDuringASlowSettledPost_IsAnsweredAfterIt()
    {
        using var released = new ManualResetEventSlim();
        var (settle, sending) = (0, 0);
        _rig.Push.Clock.OnPoll = poll => { if (poll == 2) released.Wait(); };
        var routes = Turn();
        routes.OnPost = (r, _) => r.Computing = true;
        routes.OnRead = r => { if (Interlocked.Exchange(ref settle, 0) == 1) Reply(r); };
        _rig.Push.Webhooks.OnPost = async post =>
        {
            // The slow webhook: its settled POST is still open while the reply it sends starts the next watch.
            if (post.Said != "task INPUT_REQUIRED" || Interlocked.Exchange(ref sending, 1) == 1) return;
            await _rig.SendMessageAsync(NonBlocking("m-3", "The dark one"));
            Interlocked.Exchange(ref settle, 1);
        };

        await _rig.CallAsync("CreateTaskPushNotificationConfig", new { taskId = "d-1", id = "p-1", url = HookA });
        Interlocked.Exchange(ref settle, 1);
        released.Set();
        await _rig.Push.Dispatched.SettleAsync();

        _rig.Push.Webhooks.Finished(HookA).Should().Equal(["WORKING", "task INPUT_REQUIRED", "WORKING", "task INPUT_REQUIRED"],
            "the next watch's WORKING waits until the settled POST before it is answered");
    }

    [Fact]
    public async Task AWatch_DoesNothingUntilTheWatchBeforeItOnItsSlotIsDone()
    {
        Turn().OnRead = r => { if (r.Reads == 2) Reply(r); };
        await AddAsync("p-1", HookA);
        var previous = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var polls = 0;
        _rig.Push.Clock.OnPoll = _ => Interlocked.Increment(ref polls);

        var watch = _rig.Push.Watch(_rig.TalkRoutes()).RunAsync(new A2aPushWatchStart("d-1", Registrant, "Bearer agent", Sent, 30, 15),
            new A2aPushWatchLease(new object(), Sent, previous.Task, () => { }), CancellationToken.None);
        var (pollsBefore, postsBefore) = (Volatile.Read(ref polls), _rig.Push.Webhooks.Posts.Count);
        previous.SetResult();
        await watch;

        (pollsBefore, postsBefore).Should().Be((0, 0), "the watch before it may still be posting its settled task");
        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task INPUT_REQUIRED");
    }

    [Fact]
    public async Task APostWithATimeoutBelowOneSecond_StillGoesOut()
    {
        var delivery = new A2aPushDelivery("p-1", HookA, null, null, null);

        await _rig.Push.Poster().PostAsync("d-1", delivery, new { statusUpdate = new { status = new { state = "TASK_STATE_WORKING" } } }, 0,
            CancellationToken.None);

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING");
        _rig.Push.PosterLog.Warnings.Should().BeEmpty("a timeout under a second is clamped to one");
    }

    [Fact]
    public async Task ADeletedConversation_PostsCanceledOnce_ToTheWebhooksReadLast()
    {
        Turn().OnRead = r =>
        {
            if (r.Reads != 2) return;
            r.Open = false;
            _rig.Push.Targets.Forget("d-1");
        };
        await AddAsync("p-1", HookA);

        await WatchAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task CANCELED");
    }

    [Fact]
    public async Task AWebhookWhoseCredentialDoesNotOpen_IsSkipped()
    {
        Turn().OnRead = r => { if (r.Reads == 2) Reply(r); };
        await AddAsync("p-1", HookA);
        await AddAsync("p-2", HookB);
        _rig.Push.Targets.Unreadable["p-2"] = "its credentials cannot open: no master key is configured";

        await WatchAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING", "task INPUT_REQUIRED");
        _rig.Push.Webhooks.Said(HookB).Should().BeEmpty("it is never posted to without its Authorization");
        _rig.Push.PosterLog.Warnings.Should().Contain(w => w.Contains("p-2") && w.Contains("no master key"));
    }

    [Fact]
    public async Task TheWatch_EndsAfterTheIdleWait_PostingNoSettledTask()
    {
        Turn();
        await AddAsync("p-1", HookA);

        await WatchAsync(waitSeconds: 3);

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING");
    }

    [Fact]
    public async Task TheWatch_EndsOnARefusedRead_LoggingWhy()
    {
        Turn().OnRead = r => { if (r.Reads == 2) r.ReadStatus = HttpStatusCode.Forbidden; };
        await AddAsync("p-1", HookA);

        await WatchAsync();

        _rig.Push.Webhooks.Said(HookA).Should().Equal("WORKING");
        _rig.Push.WatchLog.Warnings.Should().ContainSingle().Which.Should().Contain("403").And.Contain("may no longer read it");
    }

    [Fact]
    public async Task AFailedPost_IsLoggedWithoutUrlOrSecret_AndTheOthersAreStillPosted()
    {
        Turn().OnRead = r => { if (r.Reads == 2) Reply(r); };
        await AddAsync("p-1", HookA);
        await AddAsync("p-2", HookB);
        _rig.Push.Webhooks.Unreachable.Add(HookA);

        await WatchAsync();

        _rig.Push.Webhooks.Said(HookA).Should().HaveCount(2, "one attempt per event");
        _rig.Push.Webhooks.Said(HookB).Should().Equal("WORKING", "task INPUT_REQUIRED");
        var warnings = _rig.Push.PosterLog.Lines;
        warnings.Should().HaveCount(2).And.OnlyContain(w => w.Contains("p-1") && w.Contains("could not be reached"));
        warnings.Should().NotContain(w => w.Contains("93.184.216.34") || w.Contains("cred-p-1") || w.Contains("tok-p-1"));
    }

    private FakeDialogRoutes Turn()
    {
        var routes = _rig.Opened("d-1");
        routes.Transcript.Add(("user", "And the footer?"));
        routes.Computing = true;
        return routes;
    }

    private static void Reply(FakeDialogRoutes routes, string text = "Which footer?")
    {
        routes.Computing = false;
        routes.Transcript.Add(("assistant", text));
    }

    private static object NonBlocking(string id, string text) => new
    {
        message = new { messageId = id, role = "ROLE_USER", parts = new[] { new { text } }, taskId = "d-1" },
        configuration = new { returnImmediately = true },
    };

    private static string Text(A2aWebhookPost post) =>
        post.Body["task"]!["status"]!["message"]!["parts"]![0]!["text"]!.GetValue<string>();

    private Task AddAsync(string id, string url) => _rig.Push.Targets.AddAsync(new A2aPushTargetInput("d-1", "s-d-1", Registrant, id, url, "Bearer",
        new SecretInput($"cred-{id}"), new SecretInput($"tok-{id}")), "ann", CancellationToken.None);

    private Task WatchAsync(int waitSeconds = 30) => _rig.Push.Watch(_rig.TalkRoutes())
        .RunAsync(new A2aPushWatchStart("d-1", Registrant, "Bearer agent", Sent, waitSeconds, 15),
            new A2aPushWatchLease(new object(), Sent, Task.CompletedTask, () => { }), CancellationToken.None);
}
