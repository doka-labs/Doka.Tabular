namespace Doka.Tabular;

/// <summary>Tracks the bytes that reach a caller-owned output stream.</summary>
internal sealed class TrackingWriteStream : Stream
{
    private readonly Stream _inner;

    public TrackingWriteStream(
        Stream inner
    )
    {
        _inner = inner;
    }

    public long BytesWritten { get; private set; }

    /// <summary>Gets whether a write to the inner stream threw, so that the landed bytes are unknown.</summary>
    public bool WriteFailed { get; private set; }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => BytesWritten;
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
        try
        {
            _inner.Flush();
        }
        catch
        {
            WriteFailed = true;
            throw;
        }
    }

    public override async Task FlushAsync(
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _inner
                .FlushAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // WHY: An interrupted write, also a canceled one, may already have handed bytes to the stream.
            WriteFailed = true;
            throw;
        }
    }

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
    ) => Write(buffer.AsSpan(offset, count));

    public override void Write(
        ReadOnlySpan<byte> buffer
    )
    {
        try
        {
            _inner.Write(buffer);
        }
        catch
        {
            WriteFailed = true;
            throw;
        }

        BytesWritten += buffer.Length;
    }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await _inner
                .WriteAsync(buffer, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // WHY: An interrupted write, also a canceled one, may already have handed bytes to the stream.
            WriteFailed = true;
            throw;
        }

        BytesWritten += buffer.Length;
    }

    public override Task WriteAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken)
        .AsTask();
}
