using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace Doka.Tabular;

/// <summary>
/// Write-once content of an own temporary file, encrypted with AES-GCM under a key that exists only in this instance.
/// The content is written once from the start, then sealed, and then read with seeking. Each chunk of
/// <see cref="ChunkBytes" /> plain bytes is stored as its cipher text and a tag, so that a read decrypts only the chunk
/// it needs; a changed or shortened file fails the read.
/// </summary>
internal sealed class ProtectedFileStream : Stream
{
    public const int ChunkBytes = 64 * 1024;

    private const int NonceBytes = 12;

    private const int TagBytes = 16;

    private readonly AesGcm _aes;
    private readonly FileStream _file;
    private readonly byte[] _key = new byte[32];
    private readonly byte[] _plain = ArrayPool<byte>.Shared.Rent(ChunkBytes);
    private readonly byte[] _stored = ArrayPool<byte>.Shared.Rent(ChunkBytes + TagBytes);
    private long _cachedChunk = -1;
    private bool _disposed;
    private int _pending;
    private long _position;
    private bool _sealed;

    /// <param name="file">The opened own file; the stream reads and writes it at explicit offsets and disposes it.</param>
    public ProtectedFileStream(
        FileStream file
    )
    {
        _file = file;
        RandomNumberGenerator.Fill(_key);
        _aes = new AesGcm(_key, TagBytes);
    }

    public override bool CanRead => _sealed && !_disposed;

    public override bool CanSeek => _sealed && !_disposed;

    public override bool CanWrite => !_sealed && !_disposed;

    /// <summary>Gets the plain length written so far.</summary>
    public override long Length => PlainLength;

    public override long Position
    {
        get => _sealed
            ? _position
            : PlainLength;
        set
        {
            RequireSealed();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    private long PlainLength { get; set; }

    private SafeFileHandle Handle => _file.SafeFileHandle;

    public override void Flush() { }

    public override Task FlushAsync(
        CancellationToken cancellationToken
    ) => Task.CompletedTask;

    /// <summary>Stores the last incomplete chunk and switches to reading from position 0; later writes fail.</summary>
    public async Task SealAsync(
        CancellationToken cancellationToken
    )
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_sealed)
        {
            return;
        }

        if (_pending > 0)
        {
            await StoreChunkAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        _sealed = true;
        _position = 0;
    }

    public override void Write(
        byte[] buffer,
        int offset,
        int count
    ) => Write(buffer.AsSpan(offset, count));

    public override void Write(
        ReadOnlySpan<byte> buffer
    )
    {
        RequireWritable();
        while (!buffer.IsEmpty)
        {
            var taken = Take(buffer);
            buffer = buffer[taken..];
            if (_pending == ChunkBytes)
            {
                StoreChunk();
            }
        }
    }

    public override Task WriteAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken)
        .AsTask();

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        RequireWritable();
        while (!buffer.IsEmpty)
        {
            var taken = Take(buffer.Span);
            buffer = buffer[taken..];
            if (_pending == ChunkBytes)
            {
                await StoreChunkAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    public override int Read(
        byte[] buffer,
        int offset,
        int count
    ) => Read(buffer.AsSpan(offset, count));

    public override int Read(
        Span<byte> buffer
    )
    {
        RequireSealed();
        if (buffer.IsEmpty
            || _position >= PlainLength)
        {
            return 0;
        }

        var chunk = ChunkOf(_position);
        if (chunk != _cachedChunk)
        {
            var length = StoredBytesOf(chunk);
            var read = RandomAccess.Read(Handle, _stored.AsSpan(0, length), StoredOffset(chunk));
            Decrypt(chunk, read);
        }

        return CopyFromChunk(chunk, buffer);
    }

    public override Task<int> ReadAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    ) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken)
        .AsTask();

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        RequireSealed();
        if (buffer.IsEmpty
            || _position >= PlainLength)
        {
            return 0;
        }

        var chunk = ChunkOf(_position);
        if (chunk != _cachedChunk)
        {
            var length = StoredBytesOf(chunk);
            var read = await RandomAccess
                .ReadAsync(Handle, _stored.AsMemory(0, length), StoredOffset(chunk), cancellationToken)
                .ConfigureAwait(false);

            Decrypt(chunk, read);
        }

        return CopyFromChunk(chunk, buffer.Span);
    }

    public override long Seek(
        long offset,
        SeekOrigin origin
    )
    {
        RequireSealed();
        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => PlainLength + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, "The seek origin is not defined."),
        };

        if (target < 0)
        {
            throw new IOException("A seek before the start of the temporary content is not possible.");
        }

        _position = target;

        return _position;
    }

    public override void SetLength(
        long value
    ) => throw new NotSupportedException();

    protected override void Dispose(
        bool disposing
    )
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _aes.Dispose();
            CryptographicOperations.ZeroMemory(_key);
            CryptographicOperations.ZeroMemory(_plain);
            ArrayPool<byte>.Shared.Return(_plain);
            ArrayPool<byte>.Shared.Return(_stored);
            _file.Dispose();
        }

        base.Dispose(disposing);
    }

    private static long ChunkOf(
        long plainPosition
    ) => plainPosition / ChunkBytes;

    private static long StoredOffset(
        long chunk
    ) => chunk * (ChunkBytes + TagBytes);

    private static void NonceOf(
        long chunk,
        Span<byte> nonce
    )
    {
        // WHY: The key belongs to this file alone and every chunk is encrypted once, so the chunk index is a unique
        // nonce; it also binds each chunk to its position, which detects swapped chunks.
        nonce.Clear();
        BinaryPrimitives.WriteInt64LittleEndian(nonce, chunk);
    }

    private int Take(
        ReadOnlySpan<byte> buffer
    )
    {
        var taken = Math.Min(buffer.Length, ChunkBytes - _pending);
        buffer[..taken]
            .CopyTo(_plain.AsSpan(_pending));

        _pending += taken;
        PlainLength += taken;

        return taken;
    }

    private void StoreChunk()
    {
        var chunk = ChunkOf(PlainLength - _pending);
        var stored = Encrypt();
        RandomAccess.Write(Handle, _stored.AsSpan(0, stored), StoredOffset(chunk));
        _pending = 0;
    }

    private async Task StoreChunkAsync(
        CancellationToken cancellationToken
    )
    {
        var chunk = ChunkOf(PlainLength - _pending);
        var stored = Encrypt();
        await RandomAccess
            .WriteAsync(Handle, _stored.AsMemory(0, stored), StoredOffset(chunk), cancellationToken)
            .ConfigureAwait(false);

        _pending = 0;
    }

    /// <summary>Encrypts the pending plain bytes into the stored buffer; returns the stored length.</summary>
    private int Encrypt()
    {
        Span<byte> nonce = stackalloc byte[NonceBytes];
        NonceOf(ChunkOf(PlainLength - _pending), nonce);
        _aes.Encrypt(
            nonce,
            _plain.AsSpan(0, _pending),
            _stored.AsSpan(0, _pending),
            _stored.AsSpan(_pending, TagBytes));

        // WHY: Plain bytes of a stored chunk must not stay in the reused buffer longer than needed.
        CryptographicOperations.ZeroMemory(_plain.AsSpan(0, _pending));

        return _pending + TagBytes;
    }

    private int StoredBytesOf(
        long chunk
    ) => (int)Math.Min(ChunkBytes, PlainLength - chunk * ChunkBytes) + TagBytes;

    /// <summary>Decrypts the stored chunk of <paramref name="read" /> bytes into the plain buffer.</summary>
    private void Decrypt(
        long chunk,
        int read
    )
    {
        if (read != StoredBytesOf(chunk))
        {
            throw new IOException("The temporary content is shorter than written.");
        }

        Span<byte> nonce = stackalloc byte[NonceBytes];
        NonceOf(chunk, nonce);
        var plainLength = read - TagBytes;
        try
        {
            _aes.Decrypt(
                nonce,
                _stored.AsSpan(0, plainLength),
                _stored.AsSpan(plainLength, TagBytes),
                _plain.AsSpan(0, plainLength));
        }
        catch (AuthenticationTagMismatchException exception)
        {
            _cachedChunk = -1;

            throw new IOException("The temporary content was changed after it was written.", exception);
        }

        _cachedChunk = chunk;
    }

    private int CopyFromChunk(
        long chunk,
        Span<byte> buffer
    )
    {
        var start = (int)(_position - chunk * ChunkBytes);
        var available = (int)Math.Min(ChunkBytes - start, PlainLength - _position);
        var count = Math.Min(available, buffer.Length);
        _plain
            .AsSpan(start, count)
            .CopyTo(buffer);

        _position += count;

        return count;
    }

    private void RequireWritable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_sealed)
        {
            throw new NotSupportedException("The temporary content is sealed and can only be read.");
        }
    }

    private void RequireSealed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_sealed)
        {
            throw new NotSupportedException("The temporary content can be read only after it is sealed.");
        }
    }
}
