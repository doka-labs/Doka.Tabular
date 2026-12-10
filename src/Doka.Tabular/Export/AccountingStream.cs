namespace Doka.Tabular;

/// <summary>Write stream over an own temporary file that accounts its size against the temporary budget.</summary>
internal sealed class AccountingStream : Stream
{
    private readonly TemporaryFile _file;

    public AccountingStream(
        TemporaryFile file
    )
    {
        _file = file;
    }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => _file.Stream.Length;

    public override long Position
    {
        get => _file.Stream.Position;
        set => throw new NotSupportedException();
    }

    public override void Flush() => _file.Stream.Flush();

    public override Task FlushAsync(
        CancellationToken cancellationToken
    ) => _file.Stream.FlushAsync(cancellationToken);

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
    )
    {
        _file.Account(_file.Stream.Position + count);
        _file.Stream.Write(buffer, offset, count);
    }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        _file.Account(_file.Stream.Position + buffer.Length);
        await _file
            .Stream
            .WriteAsync(buffer, cancellationToken)
            .ConfigureAwait(false);
    }

    public override Task WriteAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken)
        .AsTask();
}
