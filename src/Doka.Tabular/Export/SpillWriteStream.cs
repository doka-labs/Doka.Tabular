namespace Doka.Tabular;

/// <summary>Write side of a <see cref="SpillBuffer" /> as a stream.</summary>
internal sealed class SpillWriteStream : Stream
{
    private readonly SpillBuffer _buffer;

    public SpillWriteStream(
        SpillBuffer buffer
    )
    {
        _buffer = buffer;
    }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => _buffer.Length;

    public override long Position
    {
        get => _buffer.Length;
        set => throw new NotSupportedException();
    }

    public override void Flush() { }

    public override Task FlushAsync(
        CancellationToken cancellationToken
    ) => Task.CompletedTask;

    public override int Read(
        byte[] buffer,
        int offset,
        int count
    ) => throw new NotSupportedException();

    public override long Seek(
        long offset,
        SeekOrigin origin
    ) => throw new NotSupportedException();

    public override void SetLength(
        long value
    ) => throw new NotSupportedException();

    public override void Write(
        byte[] buffer,
        int offset,
        int count
    ) => _buffer
        .WriteAsync(buffer.AsMemory(offset, count), CancellationToken.None)
        .GetAwaiter()
        .GetResult();

    public override ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default
    ) => new(_buffer.WriteAsync(buffer, cancellationToken));

    public override Task WriteAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) => _buffer.WriteAsync(buffer.AsMemory(offset, count), cancellationToken);
}
