namespace Doka.Tabular;

/// <summary>
/// An own temporary file of a call: plain for an export that is renamed into its target, protected for a buffer.
/// </summary>
internal sealed class TemporaryFile
{
    private readonly TemporaryFiles _owner;
    private long _accounted;
    private bool _deleted;

    public TemporaryFile(
        TemporaryFiles owner,
        string path,
        Stream stream
    )
    {
        _owner = owner;
        Path = path;
        Stream = stream;
    }

    public string Path { get; }

    public Stream Stream { get; }

    /// <summary>Accounts written bytes against the temporary budget.</summary>
    public void Account(
        long totalLength
    )
    {
        // WHY: The budget counts content bytes, so a limit stays the size of the input or output it allows; the
        // tags of a protected file add 16 bytes per 64 KiB on top.
        if (totalLength > _accounted)
        {
            _owner.Reserve(totalLength - _accounted);
            _accounted = totalLength;
        }
    }

    /// <summary>Completes the writing: seals a protected buffer for reading, or flushes a plain file.</summary>
    public Task CompleteAsync(
        CancellationToken cancellationToken
    ) => Stream is ProtectedFileStream protectedStream
        ? protectedStream.SealAsync(cancellationToken)
        : Stream.FlushAsync(cancellationToken);

    public bool TryDelete()
    {
        if (_deleted)
        {
            return true;
        }

        try
        {
            Stream.Dispose();
            File.Delete(Path);
            _deleted = true;
            _owner.Release(this, _accounted);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Hands the open file to a stream that outlives the call; the cleanup of the call no longer deletes it, the owning
    /// stream does on dispose.
    /// </summary>
    public void HandOver()
    {
        _owner.Release(this, _accounted);
        _accounted = 0;
    }

    /// <summary>Closes the stream and hands the file over, for example for a publication rename.</summary>
    public void Detach()
    {
        Stream.Dispose();
        _deleted = true;
        _owner.Release(this, _accounted);
    }
}
