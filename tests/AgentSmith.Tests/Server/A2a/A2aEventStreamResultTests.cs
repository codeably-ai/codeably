using AgentSmith.Server.A2a;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using static AgentSmith.Tests.Server.A2a.A2aStreamFrames;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: the SSE writer — a write on a dead connection ends the stream quietly, logging nothing; a stream
/// that fails ends with a logged -32603 error event, and that last write on a dead connection is swallowed too.
/// </summary>
public sealed class A2aEventStreamResultTests
{
    private readonly CapturingLogger<A2aDispatcher> _logger = new();

    [Fact]
    public async Task ADeadConnection_EndsTheStreamQuietly()
    {
        var http = Http(new DeadAfter(1));

        await Result(Rest(Working)).ExecuteAsync(http);

        _logger.Lines.Should().BeEmpty("a connection reset is no error");
    }

    [Fact]
    public async Task AFailingStream_EndsWithALoggedInternalError()
    {
        var body = new MemoryStream();

        await Result(Rest(Fails)).ExecuteAsync(Http(body));

        Data(System.Text.Encoding.UTF8.GetString(body.ToArray())).Select(Said).Should().Equal("WORKING", "error -32603");
        _logger.Lines.Should().ContainSingle();
    }

    [Fact]
    public async Task AFailingStreamOnADeadConnection_SwallowsTheLastWrite()
    {
        var write = () => Result(Rest(Fails)).ExecuteAsync(Http(new DeadAfter(1)));

        await write.Should().NotThrowAsync();
    }

    private A2aEventStreamResult Result(IAsyncEnumerable<A2aStreamEvent> rest) =>
        new(1, new A2aEventStream(new A2aTask("d-1", "d-1", new A2aTaskStatus(A2aTaskStates.Working)), rest), _logger);

    private static DefaultHttpContext Http(Stream body) => new() { Response = { Body = body } };

    private static async IAsyncEnumerable<A2aStreamEvent> Rest(Func<A2aStreamEvent> next)
    {
        await Task.Yield();
        yield return next();
    }

    private static A2aStreamEvent Working() => A2aStreamEvent.Of("d-1", new A2aTaskStatus(A2aTaskStates.Working));

    private static A2aStreamEvent Fails() => throw new InvalidOperationException("the view reader broke");

    /// <summary>A response body whose connection dies after a number of writes, as Kestrel's does on a reset.</summary>
    private sealed class DeadAfter(int writes) : MemoryStream
    {
        private int _left = writes;

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            _left-- > 0 ? base.WriteAsync(buffer, cancellationToken) : throw new IOException("Connection reset by peer");
    }
}
