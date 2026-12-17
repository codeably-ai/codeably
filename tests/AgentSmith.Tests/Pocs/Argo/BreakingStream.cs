using System.Text;

namespace AgentSmith.Tests.Pocs.Argo;

/// <summary>2026-12-17-3524b: a response body that sends <paramref name="sent"/> and then breaks, as a dropped connection
/// does while a stream is read.</summary>
internal sealed class BreakingStream(string sent) : Stream
{
    private readonly MemoryStream _sent = new(Encoding.UTF8.GetBytes(sent));

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) =>
        _sent.Read(buffer, offset, count) is var read and > 0 ? read : throw new IOException("The connection was reset.");

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
